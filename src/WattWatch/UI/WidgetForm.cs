using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using WattWatch.Devices;

namespace WattWatch.UI;

/// <summary>Mały, przeciągalny widget na pulpicie z poziomami baterii.</summary>
public sealed class WidgetForm : Form
{
    private readonly Func<IReadOnlyList<DeviceSlot>> _getSlots;
    private IReadOnlyList<DeviceSlot> _slots = [];
    private readonly Settings _settings;
    private MenuPalette _p = MenuPalette.Dark;
    private Fonts? _fonts;

    /// <summary>Czcionki tworzone raz na DPI, a nie przy każdym malowaniu.</summary>
    private sealed class Fonts(float s) : IDisposable
    {
        public float Scale { get; } = s;
        public Font Glyph { get; } = new(Glyphs.Family, 17f * s, GraphicsUnit.Pixel);
        public Font Bolt { get; } = new(Glyphs.Family, 13f * s, GraphicsUnit.Pixel);
        public Font Name { get; } = new(FluentMenu.UiFamily, 12.5f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        public Font Sub { get; } = new(FluentMenu.UiFamily, 11.5f * s, GraphicsUnit.Pixel);
        public Font Pct { get; } = new(FluentMenu.UiFamily, 20f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        public Font Mini { get; } = new(FluentMenu.UiFamily, 15f * s, FontStyle.Bold, GraphicsUnit.Pixel);

        public void Dispose()
        {
            Glyph.Dispose(); Bolt.Dispose(); Name.Dispose(); Sub.Dispose(); Pct.Dispose(); Mini.Dispose();
        }
    }

    public WidgetForm(Func<IReadOnlyList<DeviceSlot>> slots, Settings settings, ContextMenuStrip menu)
    {
        _getSlots = slots;
        _slots = slots();
        _settings = settings;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = settings.WidgetTopMost;
        DoubleBuffered = true;
        ContextMenuStrip = menu;
        Text = "WattWatch"; // stały tytuł okna (nie tłumaczony) – po nim można znaleźć okno
        AutoScaleMode = AutoScaleMode.None;
        AccessibleName = L.AppName;

        ApplyTheme();
        ApplySettings();
        PlaceInitially();

        MouseDown += OnDrag;
        // Monitor odłączony / zmiana rozdzielczości: wracamy na zapisane miejsce (albo bezpieczne, jeśli go nie ma).
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;

        // „Zawsze na wierzchu” potrafi zniknąć po starcie systemu, uśpieniu, odblokowaniu albo restarcie
        // paska zadań – Windows zdejmuje flagę z okna, a WinForms dalej „myśli”, że jest ustawiona
        // (dlatego pomagało dopiero wyłączenie i włączenie opcji). Sprawdzamy więc u Windows i przywracamy.
        _topMostGuard.Tick += (_, _) => GuardTick();
        _hoverTimer.Tick += (_, _) => HoverTick();
        _topMostGuard.Start();
        Shown += (_, _) => ReassertSoon();
    }

    private readonly System.Windows.Forms.Timer _topMostGuard = new() { Interval = 1000 };
    private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(() => { ApplySize(); PlaceInitially(); ReassertSoon(); });
    }

    private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume && IsHandleCreated && !IsDisposed)
            BeginInvoke(ReassertSoon);
    }

    private void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionUnlock or Microsoft.Win32.SessionSwitchReason.SessionLogon
            && IsHandleCreated && !IsDisposed)
            BeginInvoke(ReassertSoon);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == TaskbarCreated) // restart Explorera / paska zadań
            ReassertSoon();
    }

    /// <summary>Po zdarzeniu systemowym okna jeszcze „się układają” – przywracamy od razu i jeszcze kilka razy.</summary>
    private void ReassertSoon()
    {
        EnsureTopMost(onlyIfLost: false);
        foreach (int delay in new[] { 1000, 4000, 10000 })
        {
            var t = new System.Windows.Forms.Timer { Interval = delay };
            t.Tick += (_, _) =>
            {
                t.Stop();
                t.Dispose();
                EnsureTopMost(onlyIfLost: false);
            };
            t.Start();
        }
    }

    /// <summary>
    /// Ustawia okno nad innymi bezpośrednio przez Windows (SetWindowPos z HWND_TOPMOST) – niezależnie
    /// od tego, co pamięta WinForms. <paramref name="onlyIfLost"/>: tylko gdy Windows zdjął flagę.
    /// </summary>
    /// <summary>
    /// Co sekundę: (1) czy Windows nie zdjął flagi „na wierzchu”, (2) czy nie przykryło nas inne okno
    /// „zawsze na wierzchu” – np. pasek zadań po kliknięciu w niego (widget może na nim stać), nakładki
    /// innych programów. Okna samego WattWatch (menu) są pomijane, żeby nie wchodzić na własne menu.
    /// </summary>
    private void GuardTick()
    {
        if (!_settings.WidgetTopMost || !Visible || !IsHandleCreated || IsDisposed || _ghost)
            return;
        bool lost = (GetWindowLong(Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0;
        if (lost || IsCovered())
        {
            if (lost)
                Log.Write("Widget: Windows zdjął „zawsze na wierzchu” – przywrócono");
            else if (Environment.TickCount64 - _lastCoverLog > 3600_000)
            {
                _lastCoverLog = Environment.TickCount64;
                Log.Write("Widget: przykryty przez inne okno „na wierzchu” – wrócił na wierzch");
            }
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }
    }

    private long _lastCoverLog = -3600_000;

    /// <summary>Czy w którymś z 5 punktów widgetu (środek, okolice rogów) leży okno innego programu.</summary>
    private bool IsCovered()
    {
        var b = Bounds;
        int dx = Math.Max(2, b.Width / 6), dy = Math.Max(2, b.Height / 4);
        var points = new[]
        {
            new Point(b.Left + b.Width / 2, b.Top + b.Height / 2),
            new Point(b.Left + dx, b.Top + dy), new Point(b.Right - dx, b.Top + dy),
            new Point(b.Left + dx, b.Bottom - dy), new Point(b.Right - dx, b.Bottom - dy),
        };
        int myPid = Environment.ProcessId;
        foreach (var pt in points)
        {
            IntPtr hit = WindowFromPoint(new NativePoint { X = pt.X, Y = pt.Y });
            if (hit == IntPtr.Zero)
                continue;
            IntPtr root = GetAncestor(hit, 2 /* GA_ROOT */);
            if (root == Handle)
                continue;
            GetWindowThreadProcessId(root, out int pid);
            if (pid != myPid)
                return true; // przykrywa nas okno innego programu
        }
        return false;
    }

    public void EnsureTopMost(bool onlyIfLost)
    {
        if (!_settings.WidgetTopMost || !Visible || !IsHandleCreated || IsDisposed)
            return;
        bool isTopMost = (GetWindowLong(Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
        if (onlyIfLost && isTopMost)
            return;
        if (!isTopMost)
            Log.Write("Widget: Windows zdjął „zawsze na wierzchu” – przywrócono");
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW – brak w Alt+Tab
            if (_ghost)
                cp.ExStyle |= 0x20 | 0x80000; // WS_EX_TRANSPARENT + WS_EX_LAYERED – kliknięcia przechodzą do okna pod spodem
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
        ApplyBorder();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplySize();
        Invalidate();
    }

    public void ApplyTheme()
    {
        _p = MenuPalette.For(Theme.LightApps);
        BackColor = _p.Background;
        ApplyBorder();
        Invalidate();
    }

    private void ApplyBorder()
    {
        if (!IsHandleCreated) return;
        int border = ColorTranslator.ToWin32(_p.Border);
        DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
    }

    /// <summary>Zawsze na wierzchu, przezroczystość, styl i blokada z ustawień.</summary>
    public void ApplySettings()
    {
        TopMost = _settings.WidgetTopMost;
        EnsureTopMost(onlyIfLost: false);
        Cursor = _settings.WidgetLocked ? Cursors.Default : Cursors.SizeAll;
        if (!_settings.WidgetHideOnHover && _ghost)
            SetGhost(false);
        if (_settings.WidgetHideOnHover) _hoverTimer.Start(); else _hoverTimer.Stop();
        _ghostAnim?.Dispose();
        Opacity = _ghost ? 0 : TargetOpacity;
        ApplySize();
        Invalidate();
    }

    // ── „Chowaj po najechaniu”: widget znika pod kursorem i przepuszcza kliknięcia ──
    private bool _ghost;
    private IDisposable? _ghostAnim;
    private readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 40 };

    /// <summary>
    /// Okno przepuszczające mysz nie dostaje zdarzeń myszy – dlatego położenie kursora sprawdzamy sami.
    /// Ctrl wstrzymuje chowanie (żeby przesunąć widget albo otworzyć jego menu prawym przyciskiem).
    /// </summary>
    private void HoverTick()
    {
        if (!_settings.WidgetHideOnHover || !Visible || IsDisposed)
            return;
        bool over = Bounds.Contains(Cursor.Position);
        bool ctrl = (ModifierKeys & Keys.Control) != 0;
        bool hide = over && !ctrl;
        if (hide != _ghost)
            SetGhost(hide);
    }

    private void SetGhost(bool on)
    {
        _ghost = on;
        UpdateStyles(); // dodaje / zdejmuje „przezroczystość dla myszy”
        double from = Opacity, to = on ? 0 : TargetOpacity;
        _ghostAnim?.Dispose();
        _ghostAnim = Anim.Run(on ? 110 : 180, t => { if (!IsDisposed) Opacity = from + (to - from) * t; });
        if (!on)
            EnsureTopMost(onlyIfLost: true);
    }

    /// <summary>Nowe odczyty – w trybie minimalnym szerokość zależy od tekstu.</summary>
    private double TargetOpacity => 1.0 - Math.Clamp(_settings.WidgetTransparency, 0, 90) / 100.0;

    // ── animacje: łagodne pojawienie się i płynne paski ──
    private readonly Dictionary<string, double> _shown = new();
    private IDisposable? _fade, _bars;

    private static int TargetOf(DeviceSlot s) => (s.Online ? s.Reading.Percent : s.LastKnownPercent) ?? 0;

    private double ShownPercent(DeviceSlot s) => _shown.TryGetValue(s.Id, out var v) ? v : TargetOf(s);

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible || !Anim.Enabled || _ghost)
            return;
        double target = TargetOpacity;
        _fade?.Dispose();
        _fade = Anim.Run(220, t => { if (!IsDisposed) Opacity = target * t; });
        AnimateBars(fromZero: true);
    }

    /// <summary>Paski / wypełnienie sylwetek płynnie dochodzą do aktualnego poziomu.</summary>
    private void AnimateBars(bool fromZero)
    {
        var from = _slots.ToDictionary(s => s.Id, s => fromZero ? 0 : ShownPercent(s));
        var to = _slots.ToDictionary(s => s.Id, TargetOf);
        if (!fromZero && from.All(kv => Math.Abs(kv.Value - to[kv.Key]) < 0.5))
            return;
        _bars?.Dispose();
        _bars = Anim.Run(500, t =>
        {
            foreach (var (id, a) in from)
                _shown[id] = a + (to[id] - a) * t;
            Invalidate();
        });
    }

    public void DataChanged()
    {
        _slots = _getSlots();
        if (Visible)
            AnimateBars(fromZero: false);
        ApplySize();
        Invalidate();
    }

    private float S => DeviceDpi / 96f;

    private bool Minimal => _settings.WidgetStyle == WidgetStyle.Minimal;

    private void ApplySize()
    {
        Size size;
        if (_slots.Count == 0)
        {
            EnsureFonts(S);
            var t = TextRenderer.MeasureText(L.NoActiveDevices, _fonts!.Sub, Size.Empty, TextFormatFlags.NoPadding);
            size = new Size(t.Width + (int)(28 * S), (int)(36 * S));
        }
        else if (Minimal)
        {
            float s = S;
            EnsureFonts(s);
            float w = 2 * MinPad * s;
            foreach (var slot in _slots)
                w += MinIcon * s + MinGap * s + MeasurePct(slot).Width + (Charging(slot) ? MinBolt * s : 0);
            w += (_slots.Count - 1) * MinBetween * s;
            size = new Size((int)Math.Ceiling(w), (int)(36 * s));
        }
        else
        {
            // szerokość dopasowana do najdłuższej nazwy (np. „Logitech G Pro X Superlight 2”), min. 290 px
            float s = S;
            EnsureFonts(s);
            const TextFormatFlags mf = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            float need = 290 * s;
            foreach (var slot in _slots)
            {
                float name = TextRenderer.MeasureText(slot.Name, _fonts!.Name, Size.Empty, mf).Width;
                float pct = TextRenderer.MeasureText(slot.PercentText, _fonts.Pct, Size.Empty, mf).Width
                            + (Charging(slot) ? 18 * s : 0);
                need = Math.Max(need, (10 + 34 + 10) * s + name + 10 * s + pct + 14 * s);
            }
            size = new Size((int)Math.Ceiling(Math.Min(need, 520 * s)), (int)((8 + _slots.Count * 62) * s));
        }
        if (ClientSize != size)
        {
            ClientSize = size;
            KeepOnScreen();
        }
    }

    /// <summary>
    /// Lewy górny róg zostaje tam, gdzie postawił go użytkownik. Tylko gdy po zmianie rozmiaru widget
    /// wystawałby poza ekran, jest chwilowo przesuwany – bez nadpisywania zapisanego położenia.
    /// </summary>
    private void KeepOnScreen()
    {
        if (_settings.WidgetX is not int x || _settings.WidgetY is not int y)
            return;
        // Cały ekran monitora (nie tylko obszar roboczy) – widget wolno postawić także na pasku zadań.
        var b = Screen.FromPoint(new Point(x, y)).Bounds;
        int left = Math.Max(b.Left, Math.Min(x, b.Right - Width));
        int top = Math.Max(b.Top, Math.Min(y, b.Bottom - Height));
        if (Location != new Point(left, top))
            Location = new Point(left, top);
    }

    private const float MinPad = 12, MinIcon = 20, MinGap = 6, MinBetween = 16, MinBolt = 13;

    private static bool Charging(DeviceSlot slot) => slot.Reading is { State: DeviceState.Online, Charging: true };

    private Size MeasurePct(DeviceSlot slot) =>
        TextRenderer.MeasureText(PctText(slot), _fonts!.Mini, Size.Empty, TextFormatFlags.NoPadding);

    private static string PctText(DeviceSlot slot) => slot.PercentText;

    private void EnsureFonts(float s)
    {
        if (_fonts is null || Math.Abs(_fonts.Scale - s) > 0.01f)
        {
            _fonts?.Dispose();
            _fonts = new Fonts(s);
        }
    }

    /// <summary>
    /// Stawia widget w zapisanym miejscu. Jeśli tego miejsca nie ma (np. odłączony monitor),
    /// używa prawego dolnego rogu ekranu głównego – ale zapisanego położenia NIE nadpisuje,
    /// więc po podłączeniu monitora widget wraca na swoje miejsce.
    /// </summary>
    private void PlaceInitially()
    {
        if (_settings.WidgetX is int x && _settings.WidgetY is int y)
        {
            var r = new Rectangle(x, y, Math.Max(Width, 40), Math.Max(Height, 20));
            if (Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(r)))
            {
                Location = new Point(x, y);
                KeepOnScreen();
                return;
            }
        }
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
    }

    /// <summary>Przywraca domyślne położenie (prawy dolny róg ekranu głównego) i zapomina zapisane.</summary>
    public void ResetPosition()
    {
        _settings.WidgetX = null;
        _settings.WidgetY = null;
        PlaceInitially();
        _settings.Save();
    }

    /// <summary>Przeciąganie lewym przyciskiem; po puszczeniu położenie od razu trafia do settings.json.</summary>
    private void OnDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _settings.WidgetLocked)
            return;
        ReleaseCapture();
        // Pętla przeciągania systemu – wraca dopiero po puszczeniu przycisku.
        SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, 0x2 /* HTCAPTION */, 0);
        _settings.WidgetX = Left;
        _settings.WidgetY = Top;
        _settings.Save();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float s = S;
        EnsureFonts(s);
        var f = _fonts!;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        if (_slots.Count == 0)
        {
            TextRenderer.DrawText(g, L.NoActiveDevices, f.Sub, ClientRectangle, _p.Secondary,
                flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        if (Minimal)
        {
            PaintMinimal(g, f, s, flags);
            return;
        }

        float y = 4 * s;
        foreach (var slot in _slots)
        {
            var reading = slot.Reading;
            bool online = reading.State == DeviceState.Online;
            int? pct = online ? reading.Percent : slot.LastKnownPercent;
            var row = new RectangleF(10 * s, y, ClientSize.Width - 20 * s, 62 * s);

            // Symbol urządzenia w kółku
            float cs = 34 * s;
            var circle = new RectangleF(row.X, row.Y + (row.Height - cs) / 2, cs, cs);
            using (var cb = new SolidBrush(_p.Hover))
                g.FillEllipse(cb, circle);
            float inset = cs * 0.24f;
            TrayIconRenderer.DrawKindIcon(g, slot.Kind, RectangleF.Inflate(circle, -inset, -inset), online ? _p.Text : _p.Disabled);

            float textX = circle.Right + 10 * s;
            float right = row.Right - 4 * s;

            // Procent (+ glif błyskawicy przy ładowaniu)
            string pctText = slot.PercentText;
            var pctSize = TextRenderer.MeasureText(g, pctText, f.Pct, Size.Empty, flags);
            float pctX = right - pctSize.Width;
            Color pctColor = !online ? _p.Disabled : reading.Charging ? _p.AccentText : pct <= 15 ? _p.Danger : _p.Text;
            TextRenderer.DrawText(g, pctText, f.Pct, new Point((int)pctX, (int)(row.Y + 11 * s)), pctColor, flags);
            if (online && reading.Charging)
            {
                TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)(pctX - 16 * s), (int)(row.Y + 17 * s)), _p.AccentText, flags);
                pctX -= 18 * s;
            }

            // Nazwa i stan
            string sub = slot.ShortStatus;
            var nameRect = new Rectangle((int)textX, (int)(row.Y + 11 * s), (int)(pctX - textX - 6 * s), (int)(17 * s));
            TextRenderer.DrawText(g, slot.Name, f.Name, nameRect, _p.Text, flags | TextFormatFlags.EndEllipsis);
            var subRect = new Rectangle((int)textX, (int)(row.Y + 29 * s), (int)(right - textX), (int)(15 * s));
            TextRenderer.DrawText(g, sub, f.Sub, subRect, _p.Secondary, flags | TextFormatFlags.EndEllipsis);

            // Pasek
            float barY = row.Bottom - 13 * s, barH = 4 * s, barW = right - textX;
            FluentMenu.FillRounded(g, _p.Track, new RectangleF(textX, barY, barW, barH), barH / 2);
            double shownPct = ShownPercent(slot);
            if (pct is int lv && lv > 0 && shownPct > 0.01)
            {
                var c = online ? _p.Level(lv, reading.Charging) : _p.Disabled;
                FluentMenu.FillRounded(g, c, new RectangleF(textX, barY, Math.Max(barH, (float)(barW * shownPct / 100)), barH), barH / 2);
            }

            y += 62 * s;
        }
    }

    /// <summary>Tryb minimalny: [sylwetka myszy] 29%   [sylwetka słuchawek] 48%.</summary>
    private void PaintMinimal(Graphics g, Fonts f, float s, TextFormatFlags flags)
    {
        float x = MinPad * s;
        float h = ClientSize.Height;
        foreach (var slot in _slots)
        {
            var r = slot.Reading;
            bool online = r.State == DeviceState.Online;
            int? pct = online ? r.Percent : slot.LastKnownPercent;

            float icon = MinIcon * s;
            var fill = !online ? _p.Disabled : _p.Level(pct ?? 0, r.Charging);
            var outline = !online ? _p.Disabled : !r.Charging && pct <= 15 ? _p.Danger : _p.Text;
            TrayIconRenderer.DrawSilhouette(g, slot.Kind, (int)Math.Round(ShownPercent(slot)), fill, outline,
                Color.FromArgb(_p.Light ? 45 : 70, _p.Text), new RectangleF(x, (h - icon) / 2, icon, icon));
            x += icon + MinGap * s;

            if (Charging(slot))
            {
                var bs = TextRenderer.MeasureText(g, Glyphs.Bolt, f.Bolt, Size.Empty, flags);
                TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)x, (int)((h - bs.Height) / 2)), _p.AccentText, flags);
                x += MinBolt * s;
            }

            string text = PctText(slot);
            var size = TextRenderer.MeasureText(g, text, f.Mini, Size.Empty, flags);
            Color c = !online ? _p.Disabled : r.Charging ? _p.AccentText : pct <= 15 ? _p.Danger : _p.Text;
            TextRenderer.DrawText(g, text, f.Mini, new Point((int)x, (int)((h - size.Height) / 2)), c, flags);
            x += size.Width + MinBetween * s;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
            _topMostGuard.Dispose();
            _hoverTimer.Dispose();
            _fonts?.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private const int GWL_EXSTYLE = -20, WS_EX_TOPMOST = 0x8;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint p);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string message);
}
