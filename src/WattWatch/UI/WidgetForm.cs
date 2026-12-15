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
        ApplyBorder();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplySize();
        Invalidate();
    }

    /// <summary>Ctrl + kółko myszy nad widgetem (+1 większy, -1 mniejszy).</summary>
    public event Action<int>? ScaleStep;

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if ((ModifierKeys & Keys.Control) != 0 && e.Delta != 0)
            ScaleStep?.Invoke(Math.Sign(e.Delta));
    }

    public void ApplyTheme()
    {
        _p = PaletteFor(_settings.WidgetBackground);
        BackColor = _p.Background;
        ApplyBorder();
        Invalidate();
    }

    private static MenuPalette PaletteFor(WidgetBackground background)
    {
        switch (background)
        {
            case WidgetBackground.Light:
                return MenuPalette.For(true);
            case WidgetBackground.Dark:
                return MenuPalette.For(false);
            case WidgetBackground.Black:
                return MenuPalette.For(false) with
                {
                    Background = Color.Black,
                    Hover = Color.FromArgb(0x22, 0x22, 0x22),
                    Track = Color.FromArgb(0x38, 0x38, 0x38),
                };
            case WidgetBackground.Tint:
                var p = MenuPalette.For(Theme.LightApps);
                Color Mix(Color c) => Color.FromArgb(
                    c.R + (p.Accent.R - c.R) * 14 / 100, c.G + (p.Accent.G - c.G) * 14 / 100, c.B + (p.Accent.B - c.B) * 14 / 100);
                return p with { Background = Mix(p.Background), Hover = Mix(p.Hover), Track = Mix(p.Track), Border = Mix(p.Border) };
            default:
                return MenuPalette.For(Theme.LightApps);
        }
    }

    private static readonly bool Windows11 = Environment.OSVersion.Version.Build >= 22000;

    /// <summary>Rogi i cienka ramka od Windows 11 (DWM); grubszą ramkę domalowuje <see cref="PaintFrame"/>.</summary>
    private void ApplyBorder()
    {
        if (!IsHandleCreated) return;
        int corners = _settings.WidgetCorners switch { WidgetCorners.Square => 1, WidgetCorners.Small => 3, _ => 2 }; // DWMWCP_*
        DwmSetWindowAttribute(Handle, 33, ref corners, sizeof(int));
        int border = _settings.WidgetFrame == WidgetFrame.None
            ? unchecked((int)0xFFFFFFFE) // DWMWA_COLOR_NONE
            : ColorTranslator.ToWin32(FrameColor);
        DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
    }

    private Color FrameColor
    {
        get
        {
            switch (_settings.WidgetFrameColor)
            {
                case WidgetFrameColor.Neutral:
                    return _p.Border;
                case WidgetFrameColor.App:
                    return _p.Accent;
                case WidgetFrameColor.Battery:
                    var lowest = _slots.Where(s => s.Online && s.Reading.Percent is not null).MinBy(s => s.Reading.Percent);
                    return lowest is null ? _p.Border : _p.Level(lowest.Reading.Percent!.Value, lowest.Reading.Charging);
                default:
                    return Theme.AccentFor(_p.Light, Enum.Parse<AccentColor>(_settings.WidgetFrameColor.ToString()));
            }
        }
    }

    private void PaintFrame(Graphics g)
    {
        float dpi = DeviceDpi / 96f;
        float w = _settings.WidgetFrame switch
        {
            WidgetFrame.Medium => MathF.Round(2 * dpi),
            WidgetFrame.Thick => MathF.Round(3.5f * dpi),
            WidgetFrame.Thin when !Windows11 => 1, // Windows 10 nie rysuje ramki sam
            _ => 0,
        };
        if (w <= 0)
            return;
        float radius = !Windows11 ? 0 : _settings.WidgetCorners switch { WidgetCorners.Square => 0, WidgetCorners.Small => 4 * dpi, _ => 8 * dpi };
        var inner = RectangleF.Inflate(ClientRectangle, -w, -w);
        // Wypełniamy wszystko poza wnętrzem – rogi przycina Windows, więc nie zostają szczeliny.
        using var path = new GraphicsPath(FillMode.Alternate);
        path.AddRectangle(RectangleF.Inflate(ClientRectangle, 1, 1));
        if (radius - w > 0.5f)
        {
            using var rounded = FluentMenu.RoundedPath(inner, radius - w);
            path.AddPath(rounded, false);
        }
        else
        {
            path.AddRectangle(inner);
        }
        using var brush = new SolidBrush(FrameColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillPath(brush, path);
    }

    /// <summary>Zawsze na wierzchu, przezroczystość, styl i blokada z ustawień.</summary>
    public void ApplySettings()
    {
        ApplyTheme();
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
        if (!_settings.WidgetHideOnHover || !Visible || IsDisposed || _dragging) // przeciągany nie znika po puszczeniu Ctrl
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
        ApplyBorder(); // ramka „według najniższej baterii”
        ApplySize();
        Invalidate();
    }

    private float S => DeviceDpi / 96f * _settings.WidgetScale / 100f;

    /// <summary>Wysokość wiersza w trybie pełnym – niższa bez stanu i / lub paska.</summary>
    private float RowHeight => (_settings.WidgetShowStatus, _settings.WidgetShowBars) switch
    {
        (true, true) => 62,
        (true, false) => 54,
        (false, true) => 52,
        _ => 44,
    };

    private bool Minimal => _settings.WidgetStyle == WidgetStyle.Minimal;

    private bool Horizontal => _settings.WidgetOrientation == WidgetOrientation.Horizontal;

    /// <summary>Liczba kolumn w trybie pełnym (pionowo zawsze 1) – ustala ją <see cref="ApplySize"/>.</summary>
    private int _columns = 1;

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
            size = MinimalLayout(s).Size;
        }
        else
        {
            // szerokość dopasowana do najdłuższej nazwy (np. „Logitech G Pro X Superlight 2”), min. 290 px
            // (w poziomie 200 px – kilka urządzeń obok siebie ma nie zajmować całego ekranu)
            float s = S;
            EnsureFonts(s);
            const TextFormatFlags mf = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            float need = (Horizontal ? 200 : 290) * s;
            foreach (var slot in _slots)
            {
                float name = TextRenderer.MeasureText(slot.Name, _fonts!.Name, Size.Empty, mf).Width;
                float pct = TextRenderer.MeasureText(slot.PercentText, _fonts.Pct, Size.Empty, mf).Width
                            + (Charging(slot) ? 18 * s : 0);
                need = Math.Max(need, (10 + 34 + 10) * s + name + 10 * s + pct + 14 * s);
                if (Horizontal && _settings.WidgetShowStatus) // węższa kolumna – stan („Słuchawki · ok. 3 dni”) też musi się zmieścić
                    need = Math.Max(need, (10 + 34 + 10 + 14) * s + TextRenderer.MeasureText(slot.ShortStatus, _fonts.Sub, Size.Empty, mf).Width);
            }
            int column = (int)Math.Ceiling(Math.Min(need, 520 * s));
            // Poziomo: tyle kolumn, ile mieści ekran – reszta urządzeń przechodzi do kolejnego rzędu.
            _columns = Horizontal ? Math.Clamp(HomeScreen.Bounds.Width / column, 1, _slots.Count) : 1;
            int rows = (_slots.Count + _columns - 1) / _columns;
            size = new Size(column * _columns, (int)((8 + rows * RowHeight) * s));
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
        // W trakcie przeciągania zapisane jest jeszcze STARE miejsce. Wejście na ekran o innym skalowaniu
        // zmienia rozmiar widgetu – bez tego warunku wracał wtedy na poprzedni ekran i nie dał się przenieść.
        if (_dragging)
            return;
        if (_settings.WidgetX is not int x || _settings.WidgetY is not int y)
        {
            PlaceInitially(); // położenie domyślne trzyma się prawego dolnego rogu także po zmianie rozmiaru
            return;
        }
        // Cały ekran monitora (nie tylko obszar roboczy) – widget wolno postawić także na pasku zadań.
        var b = Screen.FromPoint(new Point(x, y)).Bounds;
        int left = Math.Max(b.Left, Math.Min(x, b.Right - Width));
        int top = Math.Max(b.Top, Math.Min(y, b.Bottom - Height));
        if (Location != new Point(left, top))
            Location = new Point(left, top);
    }

    /// <summary>Monitor, na którym użytkownik postawił widget (domyślnie główny).</summary>
    private Screen HomeScreen => _settings.WidgetX is int x && _settings.WidgetY is int y
        ? Screen.FromPoint(new Point(x, y))
        : Screen.PrimaryScreen!;

    private const float MinPad = 12, MinIcon = 20, MinGap = 6, MinBetween = 16, MinBolt = 13;

    private static bool Charging(DeviceSlot slot) => slot.Reading is { State: DeviceState.Online, Charging: true };

    private bool PercentBelow => _settings.WidgetPercentBelow;

    /// <summary>Szerokość [błyskawica] + procent.</summary>
    private float PctGroupWidth(DeviceSlot slot, float s) => (Charging(slot) ? MinBolt * s : 0) + MeasurePct(slot).Width;

    /// <summary>Rozmiar okna w trybie minimalnym i pole każdego urządzenia (bez odstępów między nimi).</summary>
    private (Size Size, RectangleF[] Cells) MinimalLayout(float s)
    {
        var widths = _slots.Select(slot => PercentBelow
            ? Math.Max(MinIcon * s, PctGroupWidth(slot, s))
            : (MinIcon + MinGap) * s + PctGroupWidth(slot, s)).ToArray();
        float cellH = (PercentBelow ? 40 : MinIcon) * s;
        float padY = 8 * s;
        var cells = new RectangleF[_slots.Count];
        if (Horizontal)
        {
            float x = MinPad * s;
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new RectangleF(x, padY, widths[i], cellH);
                x += widths[i] + MinBetween * s;
            }
            return (new Size((int)Math.Ceiling(x - MinBetween * s + MinPad * s), (int)(cellH + 2 * padY)), cells);
        }
        // pionowo: wszystkie pola tej samej szerokości; z liniami odrobinę luźniej
        float gap = (PercentBelow ? 10 : 8) * s + (_settings.WidgetSeparators ? 4 * s : 0);
        float width = widths.Max();
        for (int i = 0; i < cells.Length; i++)
            cells[i] = new RectangleF(MinPad * s, padY + i * (cellH + gap), width, cellH);
        return (new Size((int)Math.Ceiling(width + 2 * MinPad * s), (int)(cells[^1].Bottom + padY)), cells);
    }

    /// <summary>Cienka linia podziału – rysowana na pełnych pikselach, żeby była ostra.</summary>
    private void DrawDivider(Graphics g, bool vertical, float at, float from, float to)
    {
        int w = Math.Max(1, (int)Math.Round(DeviceDpi / 96f));
        using var brush = new SolidBrush(_p.Track);
        int a = (int)Math.Round(at - w / 2f), start = (int)Math.Round(from), length = (int)Math.Round(to - from);
        g.FillRectangle(brush, vertical ? new Rectangle(a, start, w, length) : new Rectangle(start, a, length, w));
    }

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
        _dragging = true;
        try { SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, 0x2 /* HTCAPTION */, 0); }
        finally { _dragging = false; }
        FinishDrag();
        _settings.Save();
    }

    private bool _dragging;

    /// <summary>
    /// Nowe miejsce = ekran, na którym leży większość widgetu; wystająca część jest dosuwana do krawędzi,
    /// żeby lewy górny róg nie został na sąsiednim ekranie (tam widget wracałby przy zmianie rozmiaru).
    /// </summary>
    private void FinishDrag()
    {
        var b = Screen.FromRectangle(Bounds).Bounds;
        _settings.WidgetX = Math.Max(b.Left, Math.Min(Left, b.Right - Width));
        _settings.WidgetY = Math.Max(b.Top, Math.Min(Top, b.Bottom - Height));
        KeepOnScreen();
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
        PaintFrame(g);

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

        bool showStatus = _settings.WidgetShowStatus, showBars = _settings.WidgetShowBars;
        float pctTop = showStatus || showBars ? 11 : 8, nameTop = showStatus ? 11 : showBars ? 16 : 13;
        float column = ClientSize.Width / (float)_columns;
        if (_settings.WidgetSeparators)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                float left = i % _columns * column, top = (4 + i / _columns * RowHeight) * s;
                if (i % _columns > 0)
                    DrawDivider(g, vertical: true, left, top + 12 * s, top + (RowHeight - 12) * s);
                if (i >= _columns)
                    DrawDivider(g, vertical: false, top, left + 14 * s, left + column - 14 * s);
            }
        }
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var reading = slot.Reading;
            bool online = reading.State == DeviceState.Online;
            int? pct = online ? reading.Percent : slot.LastKnownPercent;
            var row = new RectangleF(i % _columns * column + 10 * s, (4 + i / _columns * RowHeight) * s, column - 20 * s, RowHeight * s);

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
            TextRenderer.DrawText(g, pctText, f.Pct, new Point((int)pctX, (int)(row.Y + pctTop * s)), pctColor, flags);
            if (online && reading.Charging)
            {
                TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)(pctX - 16 * s), (int)(row.Y + (pctTop + 6) * s)), _p.AccentText, flags);
                pctX -= 18 * s;
            }

            // Nazwa i stan
            var nameRect = new Rectangle((int)textX, (int)(row.Y + nameTop * s), (int)(pctX - textX - 6 * s), (int)(17 * s));
            TextRenderer.DrawText(g, slot.Name, f.Name, nameRect, _p.Text, flags | TextFormatFlags.EndEllipsis);
            if (showStatus)
            {
                var subRect = new Rectangle((int)textX, (int)(row.Y + 29 * s), (int)(right - textX), (int)(15 * s));
                TextRenderer.DrawText(g, slot.ShortStatus, f.Sub, subRect, _p.Secondary, flags | TextFormatFlags.EndEllipsis);
            }

            // Pasek
            if (!showBars)
                continue;
            float barY = row.Bottom - 13 * s, barH = 4 * s, barW = right - textX;
            FluentMenu.FillRounded(g, _p.Track, new RectangleF(textX, barY, barW, barH), barH / 2);
            double shownPct = ShownPercent(slot);
            if (pct is int lv && lv > 0 && shownPct > 0.01)
            {
                var c = online ? _p.Level(lv, reading.Charging) : _p.Disabled;
                FluentMenu.FillRounded(g, c, new RectangleF(textX, barY, Math.Max(barH, (float)(barW * shownPct / 100)), barH), barH / 2);
            }
        }
    }

    /// <summary>
    /// Tryb minimalny: sylwetka i procent obok niej (w pionie procenty wyrównane do prawej)
    /// albo procent pod sylwetką – wszystko wyśrodkowane.
    /// </summary>
    private void PaintMinimal(Graphics g, Fonts f, float s, TextFormatFlags flags)
    {
        var (_, cells) = MinimalLayout(s);
        bool below = PercentBelow, horizontal = Horizontal;
        float icon = MinIcon * s;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            var cell = cells[i];
            var r = slot.Reading;
            bool online = r.State == DeviceState.Online;
            int? pct = online ? r.Percent : slot.LastKnownPercent;

            if (_settings.WidgetSeparators && i > 0)
            {
                if (horizontal)
                    DrawDivider(g, vertical: true, (cells[i - 1].Right + cell.Left) / 2, cell.Top + 2 * s, cell.Bottom - 2 * s);
                else
                    DrawDivider(g, vertical: false, (cells[i - 1].Bottom + cell.Top) / 2, cell.Left, cell.Right);
            }

            var fill = !online ? _p.Disabled : _p.Level(pct ?? 0, r.Charging);
            var outline = !online ? _p.Disabled : !r.Charging && pct <= 15 ? _p.Danger : _p.Text;
            float iconX = below ? cell.X + (cell.Width - icon) / 2 : cell.X;
            TrayIconRenderer.DrawSilhouette(g, slot.Kind, (int)Math.Round(ShownPercent(slot)), fill, outline,
                Color.FromArgb(_p.Light ? 45 : 70, _p.Text), new RectangleF(iconX, cell.Y, icon, icon));

            // [błyskawica] procent – obok ikony do prawej krawędzi pola, pod ikoną na środku
            float group = PctGroupWidth(slot, s);
            float x = below ? cell.X + (cell.Width - group) / 2 : cell.Right - group;
            float midY = below ? cell.Bottom - 8 * s : cell.Y + cell.Height / 2;
            if (Charging(slot))
            {
                var bs = TextRenderer.MeasureText(g, Glyphs.Bolt, f.Bolt, Size.Empty, flags);
                TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)x, (int)(midY - bs.Height / 2f)), _p.AccentText, flags);
                x += MinBolt * s;
            }
            string text = PctText(slot);
            var size = TextRenderer.MeasureText(g, text, f.Mini, Size.Empty, flags);
            Color c = !online ? _p.Disabled : r.Charging ? _p.AccentText : pct <= 15 ? _p.Danger : _p.Text;
            TextRenderer.DrawText(g, text, f.Mini, new Point((int)x, (int)(midY - size.Height / 2f)), c, flags);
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
