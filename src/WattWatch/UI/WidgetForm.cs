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
    private CardFonts? _fonts;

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
        PlaceWidget();

        MouseDown += OnDrag;
        // Monitor odłączony / zmiana rozdzielczości któregokolwiek: widget zostaje w swoim miejscu na swoim monitorze.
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
            BeginInvoke(() => { ApplySize(); PlaceWidget(); ReassertSoon(); PlaceSoon(); });
    }

    /// <summary>
    /// Po zmianie ekranów Windows sam przestawia okna, czasem dopiero po chwili (np. gdy monitor się budzi) –
    /// sprawdzamy więc położenie jeszcze kilka razy.
    /// </summary>
    private void PlaceSoon()
    {
        foreach (int delay in new[] { 500, 2000, 5000 })
        {
            var t = new System.Windows.Forms.Timer { Interval = delay };
            t.Tick += (_, _) =>
            {
                t.Stop();
                t.Dispose();
                if (!IsDisposed)
                    PlaceWidget();
            };
            t.Start();
        }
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
            if (_perPixel)
                cp.ExStyle |= 0x80000; // WS_EX_LAYERED – obraz z przezroczystością każdego piksela (RenderLayered)
            if (_ghost)
                cp.ExStyle |= 0x20 | 0x80000; // WS_EX_TRANSPARENT + WS_EX_LAYERED – kliknięcia przechodzą do okna pod spodem
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _layerReady = false;
        ApplyBorder();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplySize();
        PlaceWidget(); // Windows przy zmianie skalowania przesuwa okno po swojemu
        Redraw();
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
        SetPerPixel(_settings.WidgetBackground is WidgetBackground.Glass or WidgetBackground.None);
        ApplyBorder();
        Redraw();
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
            case WidgetBackground.Glass:
            case WidgetBackground.None:
                // Jasny tekst (na „brak” z cieniem) – czytelny na każdej tapecie.
                return MenuPalette.For(false) with
                {
                    Border = Color.FromArgb(110, 255, 255, 255),
                    Hover = background == WidgetBackground.None ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(34, 255, 255, 255),
                    Track = Color.FromArgb(85, 255, 255, 255),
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
        // Bez pełnego tła rogi i ramkę rysujemy sami – Windows dodałby cień i ramkę pustego prostokąta.
        int corners = _perPixel ? 1 : _settings.WidgetCorners switch { WidgetCorners.Square => 1, WidgetCorners.Small => 3, _ => 2 }; // DWMWCP_*
        DwmSetWindowAttribute(Handle, 33, ref corners, sizeof(int));
        int border = _perPixel || _settings.WidgetFrame == WidgetFrame.None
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

    private float CornerRadius => !Windows11 && !_perPixel ? 0 : DeviceDpi / 96f * _settings.WidgetCorners switch
    {
        WidgetCorners.Square => 0,
        WidgetCorners.Small => 4,
        _ => 8,
    };

    // ── Tło „szyba” i „brak”: okno z przezroczystością każdego piksela ──
    private bool _perPixel;
    private double _alpha = 1;
    /// <summary>W trakcie tworzenia okna WinForms podaje chwilowo zły rozmiar – rysujemy dopiero po pokazaniu.</summary>
    private bool _shownOnce;

    /// <summary>Krycie całego widgetu (płynne pojawianie, chowanie, „Przezroczystość”) – w obu trybach rysowania.</summary>
    private double Alpha
    {
        get => _perPixel ? _alpha : Opacity;
        set
        {
            _alpha = value;
            if (!_perPixel)
                Opacity = value;
            else if (!SetLayerAlpha()) // samo krycie – bez rysowania całego widgetu w każdej klatce
                RenderLayered();
        }
    }

    /// <summary>Czy Windows ma już obraz widgetu (wtedy wystarczy zmienić krycie).</summary>
    private bool _layerReady;

    private bool SetLayerAlpha()
    {
        if (!_layerReady || !IsHandleCreated || IsDisposed)
            return false;
        var blend = LayerBlend;
        return UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, 2 /* ULW_ALPHA */);
    }

    private BlendFunction LayerBlend => new() { SourceConstantAlpha = (byte)Math.Round(Math.Clamp(_alpha, 0, 1) * 255), AlphaFormat = 1 };

    private void SetPerPixel(bool on)
    {
        if (on == _perPixel)
            return;
        _layerReady = false;
        _alpha = Alpha;
        if (on)
        {
            // Windows nie łączy obu rodzajów przezroczystości: najpierw zdejmujemy zwykłą (Opacity).
            Opacity = 1;
            AllowTransparency = false;
        }
        else if (IsHandleCreated)
        {
            _perPixel = false;
            UpdateStyles();
        }
        _perPixel = on;
        UpdateStyles();
        if (!on)
            Opacity = _alpha;
    }

    private void Redraw()
    {
        if (_perPixel)
            RenderLayered();
        else
            Invalidate();
    }

    /// <summary>
    /// Rysuje widget na czarnym i na białym tle – z różnicy wychodzi dokładna przezroczystość każdego piksela
    /// (także tekstu GDI, który sam jej nie zapisuje). Przy tle „brak” dochodzi miękki cień pod spodem.
    /// </summary>
    private void RenderLayered()
    {
        if (!_shownOnce || !IsHandleCreated || IsDisposed)
            return;
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w <= 0 || h <= 0)
            return;
        int[] black = RenderOn(Color.Black, w, h), white = RenderOn(Color.White, w, h);
        var alpha = new int[black.Length];
        for (int i = 0; i < black.Length; i++)
        {
            int b = black[i], n = white[i];
            int diff = Math.Min(((n >> 16) & 255) - ((b >> 16) & 255), Math.Min(((n >> 8) & 255) - ((b >> 8) & 255), (n & 255) - (b & 255)));
            int max = Math.Max((b >> 16) & 255, Math.Max((b >> 8) & 255, b & 255));
            alpha[i] = Math.Clamp(255 - diff, max, 255);
        }
        int[]? shadow = _settings.WidgetBackground == WidgetBackground.None
            ? Blur(alpha, w, h, Math.Max(1, (int)Math.Round(1.5 * DeviceDpi / 96)))
            : null;
        for (int i = 0; i < black.Length; i++)
        {
            int a = alpha[i];
            if (shadow is not null)
                a += Math.Min(190, shadow[i] * 3 / 2) * (255 - a) / 255;
            // min. 1/255: niewidoczne, ale widget nadal można złapać myszą także między ikonami
            black[i] = (Math.Max(a, 1) << 24) | (black[i] & 0xFFFFFF);
        }

        using var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
        Marshal.Copy(black, 0, data.Scan0, black.Length);
        bmp.UnlockBits(data);

        IntPtr dc = CreateCompatibleDC(IntPtr.Zero), hbmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, hbmp);
        try
        {
            var size = new NativePoint { X = w, Y = h };
            var source = new NativePoint();
            var blend = LayerBlend;
            _layerReady = UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref source, 0, ref blend, 2 /* ULW_ALPHA */);
        }
        finally
        {
            SelectObject(dc, old);
            DeleteObject(hbmp);
            DeleteDC(dc);
        }
    }

    private int[] RenderOn(Color background, int w, int h)
    {
        using var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(background);
            if (_settings.WidgetBackground == WidgetBackground.Glass)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var glass = Color.FromArgb(140, 0x14, 0x14, 0x14);
                if (CornerRadius > 0)
                {
                    FluentMenu.FillRounded(g, glass, ClientRectangle, CornerRadius);
                }
                else
                {
                    using var brush = new SolidBrush(glass);
                    g.FillRectangle(brush, ClientRectangle);
                }
            }
            PaintContent(g);
        }
        var pixels = new int[w * h];
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        bmp.UnlockBits(data);
        return pixels;
    }

    /// <summary>Rozmycie (średnia z kwadratu) – osobno w poziomie i w pionie.</summary>
    private static int[] Blur(int[] src, int w, int h, int r)
    {
        var tmp = new int[src.Length];
        var dst = new int[src.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int sum = 0;
                for (int k = Math.Max(0, x - r); k <= Math.Min(w - 1, x + r); k++)
                    sum += src[y * w + k];
                tmp[y * w + x] = sum / (2 * r + 1);
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int sum = 0;
                for (int k = Math.Max(0, y - r); k <= Math.Min(h - 1, y + r); k++)
                    sum += tmp[k * w + x];
                dst[y * w + x] = sum / (2 * r + 1);
            }
        return dst;
    }

    private void PaintFrame(Graphics g)
    {
        float dpi = DeviceDpi / 96f;
        float w = _settings.WidgetFrame switch
        {
            WidgetFrame.Medium => MathF.Round(2 * dpi),
            WidgetFrame.Thick => MathF.Round(3.5f * dpi),
            WidgetFrame.Thin when _perPixel => MathF.Round(dpi),
            WidgetFrame.Thin when !Windows11 => 1, // Windows 10 nie rysuje ramki sam
            _ => 0,
        };
        if (w <= 0)
            return;
        float radius = CornerRadius;
        var inner = RectangleF.Inflate(ClientRectangle, -w, -w);
        // Wypełniamy wszystko poza wnętrzem – rogi przycina Windows, więc nie zostają szczeliny.
        using var path = new GraphicsPath(FillMode.Alternate);
        if (_perPixel && radius > 0.5f)
        {
            using var outer = FluentMenu.RoundedPath(ClientRectangle, radius);
            path.AddPath(outer, false);
        }
        else
        {
            path.AddRectangle(_perPixel ? ClientRectangle : RectangleF.Inflate(ClientRectangle, 1, 1));
        }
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
        ApplySize();
        if (IsOpen)
        {
            _fade?.Dispose();
            Alpha = _ghost ? 0 : TargetOpacity;
        }
        Redraw();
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
        if (!_settings.WidgetHideOnHover || !Visible || !IsOpen || IsDisposed || _dragging) // przeciągany nie znika po puszczeniu Ctrl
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
        double from = Alpha, to = on ? 0 : TargetOpacity;
        _fade?.Dispose();
        _ghostAnim?.Dispose();
        _ghostAnim = Anim.Run(on ? 110 : 180, t => { if (!IsDisposed) Alpha = from + (to - from) * t; });
        if (!on)
            EnsureTopMost(onlyIfLost: true);
    }

    /// <summary>Nowe odczyty – w trybie minimalnym szerokość zależy od tekstu.</summary>
    private double TargetOpacity => 1.0 - Math.Clamp(_settings.WidgetTransparency, 0, 90) / 100.0;

    // ── animacje: łagodne pojawienie się i płynne paski ──
    private readonly Dictionary<string, double> _shown = new();
    private IDisposable? _fade, _bars;

    private static int TargetOf(DeviceSlot s) => (s.Online ? s.Reading.Percent : s.LastKnownPercent) ?? 0;

    /// <summary>Widget włączony – także w trakcie pojawiania; false już od początku znikania.</summary>
    public bool IsOpen { get; private set; }

    public void FadeIn()
    {
        IsOpen = true;
        if (Visible) // włączony ponownie, zanim zdążył zniknąć
        {
            FadeTo(_ghost ? 0 : TargetOpacity, 160);
            return;
        }
        Alpha = 0; // bez mignięcia pełnym kryciem, zanim ruszy animacja
        Show();
    }

    public void FadeOut()
    {
        IsOpen = false;
        if (!Visible)
            return;
        _ghostAnim?.Dispose();
        FadeTo(0, 130, () =>
        {
            if (!IsOpen && !IsDisposed)
                Hide();
        });
    }

    private void FadeTo(double to, int ms, Action? done = null)
    {
        double from = Alpha;
        _fade?.Dispose();
        _fade = Anim.Run(ms, t => { if (!IsDisposed) Alpha = from + (to - from) * t; }, done);
    }

    private double ShownPercent(DeviceSlot s) => _shown.TryGetValue(s.Id, out var v) ? v : TargetOf(s);

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            _shownOnce = true;
            ApplySize();
            if (_perPixel)
                RenderLayered();
        }
        if (!Visible || _ghost)
            return;
        FadeTo(TargetOpacity, 220);
        AnimateBars(fromZero: true);
    }

    /// <summary>Paski / wypełnienie sylwetek płynnie dochodzą do aktualnego poziomu.</summary>
    private void AnimateBars(bool fromZero)
    {
        foreach (string gone in _shown.Keys.Except(_slots.Select(s => s.Id)).ToList())
            _shown.Remove(gone);
        // nowe urządzenie (nieznane w _shown): pasek rośnie od zera
        var from = _slots.ToDictionary(s => s.Id, s => fromZero ? 0 : _shown.GetValueOrDefault(s.Id));
        var to = _slots.ToDictionary(s => s.Id, TargetOf);
        if (!fromZero && from.All(kv => Math.Abs(kv.Value - to[kv.Key]) < 0.5))
            return;
        _bars?.Dispose();
        _bars = Anim.Run(500, t =>
        {
            foreach (var (id, a) in from)
                _shown[id] = a + (to[id] - a) * t;
            if (!IsDisposed)
                Redraw();
        });
    }

    public void DataChanged()
    {
        _slots = _getSlots();
        if (Visible)
            AnimateBars(fromZero: false);
        ApplyBorder(); // ramka „według najniższej baterii”
        ApplySize();
        Redraw();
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
                float pct = DeviceVisuals.MeasurePercent(slot.PercentText, _fonts)
                            + (Charging(slot) ? 18 * s : 0);
                need = Math.Max(need, (10 + 34 + 11) * s + name + 10 * s + pct + 14 * s);
                if (Horizontal && _settings.WidgetShowStatus) // węższa kolumna – stan („Słuchawki · ok. 3 dni”) też musi się zmieścić
                    need = Math.Max(need, (10 + 34 + 11 + 14) * s + TextRenderer.MeasureText(slot.ShortStatus, _fonts.Sub, Size.Empty, mf).Width);
            }
            int column = (int)Math.Ceiling(Math.Min(need, 520 * s));
            // Poziomo: tyle kolumn, ile mieści ekran – reszta urządzeń przechodzi do kolejnego rzędu.
            _columns = Horizontal ? Math.Clamp(HomeBounds.Width / column, 1, _slots.Count) : 1;
            int rows = (_slots.Count + _columns - 1) / _columns;
            size = new Size(column * _columns, (int)((8 + rows * RowHeight) * s));
        }
        if (ClientSize != size)
        {
            ClientSize = size;
            PlaceWidget();
        }
    }

    /// <summary>Obszar monitora, na którym użytkownik postawił widget (domyślnie i po odłączeniu – główny).</summary>
    private Rectangle HomeBounds => FindHome()?.Bounds ?? Screen.PrimaryScreen!.Bounds;

    private MonitorArea? FindHome()
    {
        if (_settings.WidgetX is not int x || _settings.WidgetY is not int y)
            return null;
        var monitors = WidgetPlacement.Connected();
        if (_settings.WidgetMonitor is { } saved)
            return WidgetPlacement.FindHome(saved, monitors);
        // Starsze ustawienia znają same współrzędne – monitor dopisuje PlaceWidget.
        return WidgetPlacement.MostlyOn(new Rectangle(x, y, Math.Max(Width, 40), Math.Max(Height, 20)), monitors);
    }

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
            _fonts = new CardFonts(s);
        }
    }

    /// <summary>
    /// Stawia widget w zapisanym miejscu jego monitora – także gdy układ ekranów przesunął się po zmianie
    /// rozdzielczości albo gdy zmienił się rozmiar widgetu. Jeśli monitor jest odłączony, używa prawego
    /// dolnego rogu ekranu głównego. Zapisanego położenia NIE nadpisuje, więc po przywróceniu
    /// rozdzielczości albo podłączeniu monitora widget wraca dokładnie na swoje miejsce.
    /// </summary>
    private void PlaceWidget()
    {
        // W trakcie przeciągania zapisane jest jeszcze STARE miejsce. Wejście na ekran o innym skalowaniu
        // zmienia rozmiar widgetu – bez tego warunku wracał wtedy na poprzedni ekran i nie dał się przenieść.
        if (_dragging)
            return;
        Point target;
        if (FindHome() is { } home)
        {
            if (_settings.WidgetMonitor is null)
            {
                _settings.WidgetMonitor = WidgetMonitor.From(home);
                _settings.Save();
            }
            // Cały ekran monitora (nie tylko obszar roboczy) – widget wolno postawić także na pasku zadań.
            target = WidgetPlacement.Locate(new Point(_settings.WidgetX!.Value, _settings.WidgetY!.Value),
                _settings.WidgetMonitor, home.Bounds, Size);
        }
        else
        {
            var wa = Screen.PrimaryScreen!.WorkingArea;
            target = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
        }
        if (Location != target)
            Location = target;
    }

    /// <summary>Przywraca domyślne położenie (prawy dolny róg ekranu głównego) i zapomina zapisane.</summary>
    public void ResetPosition()
    {
        _settings.WidgetX = null;
        _settings.WidgetY = null;
        _settings.WidgetMonitor = null;
        PlaceWidget();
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
        var before = Location;
        try { SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, 0x2 /* HTCAPTION */, 0); }
        finally { _dragging = false; }
        if (Location == before)
            return; // samo kliknięcie – nie utrwalaj miejsca zastępczego (np. gdy monitor widgetu jest odłączony)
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
        if (WidgetPlacement.MostlyOn(Bounds, WidgetPlacement.Connected()) is { } home)
        {
            var b = home.Bounds;
            _settings.WidgetX = Math.Max(b.Left, Math.Min(Left, b.Right - Width));
            _settings.WidgetY = Math.Max(b.Top, Math.Min(Top, b.Bottom - Height));
            _settings.WidgetMonitor = WidgetMonitor.From(home);
        }
        PlaceWidget();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!_perPixel) // inaczej obraz ustawia RenderLayered
            PaintContent(e.Graphics);
    }

    private void PaintContent(Graphics g)
    {
        float s = S;
        EnsureFonts(s);
        var f = _fonts!;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = _perPixel ? TextRenderingHint.AntiAliasGridFit : TextRenderingHint.ClearTypeGridFit;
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

            // Symbol urządzenia w zabarwionym kafelku
            float cs = 34 * s;
            var badge = new RectangleF(row.X, row.Y + (row.Height - cs) / 2, cs, cs);
            DeviceVisuals.DrawBadge(g, slot, badge, _p);

            float textX = badge.Right + 11 * s;
            float right = row.Right - 4 * s;

            // Procent (+ glif błyskawicy przy ładowaniu)
            float pctX = DeviceVisuals.DrawPercent(g, slot.PercentText, f, right, row.Y + (pctTop - 1) * s, DeviceVisuals.PercentColor(slot, _p));
            if (online && reading.Charging)
            {
                TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)(pctX - 16 * s), (int)(row.Y + (pctTop + 6) * s)), _p.AccentText, flags);
                pctX -= 18 * s;
            }

            // Nazwa i stan
            var nameRect = new Rectangle((int)textX, (int)(row.Y + nameTop * s), (int)(pctX - textX - 6 * s), (int)(18 * s));
            TextRenderer.DrawText(g, slot.Name, f.Name, nameRect, _p.Text, flags | TextFormatFlags.EndEllipsis);
            if (showStatus)
            {
                var subRect = new Rectangle((int)textX, (int)(row.Y + 29 * s), (int)(right - textX), (int)(16 * s));
                TextRenderer.DrawText(g, slot.ShortStatus, f.Sub, subRect, _p.Secondary, flags | TextFormatFlags.EndEllipsis);
            }

            // Pasek
            if (!showBars)
                continue;
            var bar = new RectangleF(textX, row.Bottom - 13 * s, right - textX, 5 * s);
            DeviceVisuals.DrawBar(g, bar, pct is > 0 ? ShownPercent(slot) : 0, DeviceVisuals.LevelColor(slot, _p), _p.Track);
        }
    }

    /// <summary>
    /// Tryb minimalny: sylwetka i procent obok niej (w pionie procenty wyrównane do prawej)
    /// albo procent pod sylwetką – wszystko wyśrodkowane.
    /// </summary>
    private void PaintMinimal(Graphics g, CardFonts f, float s, TextFormatFlags flags)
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
            _fade?.Dispose();
            _bars?.Dispose();
            _ghostAnim?.Dispose();
            _fonts?.Dispose();
        }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hWnd, IntPtr screenDc, IntPtr position, ref NativePoint size,
        IntPtr sourceDc, ref NativePoint source, int colorKey, ref BlendFunction blend, int flags);

    [DllImport("user32.dll")]
    private static extern bool UpdateLayeredWindow(IntPtr hWnd, IntPtr screenDc, IntPtr position, IntPtr size,
        IntPtr sourceDc, IntPtr source, int colorKey, ref BlendFunction blend, int flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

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
