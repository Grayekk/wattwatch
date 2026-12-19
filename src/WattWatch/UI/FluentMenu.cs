using System.Runtime.CompilerServices;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using WattWatch.Devices;

namespace WattWatch.UI;

/// <summary>Kolory menu w stylu Windows 11 – kontrast tekstu ≥ 4.5:1 w obu motywach.</summary>
public sealed record MenuPalette(
    bool Light,
    Color Background,
    Color Border,
    Color Hover,
    Color Text,
    Color Secondary,
    Color Disabled,
    Color Separator,
    Color Track,
    Color Accent,
    Color AccentText,
    Color Warning,
    Color Danger)
{
    public static MenuPalette Dark { get; } = new(false,
        Background: Color.FromArgb(0x1F, 0x20, 0x23),
        Border: Color.FromArgb(0x3C, 0x3E, 0x45),
        Hover: Color.FromArgb(0x34, 0x36, 0x3C),
        Text: Color.FromArgb(0xFF, 0xFF, 0xFF),
        Secondary: Color.FromArgb(0xBD, 0xC0, 0xC8),   // ~10:1 na tle
        Disabled: Color.FromArgb(0x8D, 0x90, 0x9A),
        Separator: Color.FromArgb(0x31, 0x33, 0x39),
        Track: Color.FromArgb(0x40, 0x43, 0x4B),
        Accent: Color.FromArgb(0x3D, 0xD6, 0x8C),
        AccentText: Color.FromArgb(0x3D, 0xD6, 0x8C),   // ~8:1
        Warning: Color.FromArgb(0xFF, 0xB0, 0x20),
        Danger: Color.FromArgb(0xFF, 0x6B, 0x6B));

    public static MenuPalette LightTheme { get; } = new(true,
        Background: Color.FromArgb(0xFA, 0xFA, 0xFB),
        Border: Color.FromArgb(0xD6, 0xD8, 0xDE),
        Hover: Color.FromArgb(0xEA, 0xEB, 0xEF),
        Text: Color.FromArgb(0x17, 0x18, 0x1C),
        Secondary: Color.FromArgb(0x57, 0x5A, 0x63),   // ~6.6:1
        Disabled: Color.FromArgb(0x84, 0x88, 0x92),
        Separator: Color.FromArgb(0xE4, 0xE5, 0xEA),
        Track: Color.FromArgb(0xDC, 0xDE, 0xE4),
        Accent: Color.FromArgb(0x12, 0xA1, 0x50),
        AccentText: Color.FromArgb(0x0E, 0x6E, 0x37),   // ~6:1
        Warning: Color.FromArgb(0xC2, 0x6A, 0x00),
        Danger: Color.FromArgb(0xC4, 0x2B, 0x1C));

    /// <summary>Paleta z bieżącym kolorem aplikacji (akcentem).</summary>
    public static MenuPalette For(bool light) => (light ? LightTheme : Dark) with
    {
        Accent = Theme.AccentFor(light),
        AccentText = Theme.AccentTextFor(light),
    };

    public static MenuPalette Current => For(Theme.LightTaskbar);

    public Color Level(int percent, bool charging) =>
        charging || percent > 35 ? Accent : percent > 15 ? Warning : Danger;
}

/// <summary>Renderer odwzorowujący menu kontekstowe Windows 11: zaokrąglone podświetlenie, glify, przełączniki.</summary>
public sealed class FluentMenuRenderer(Func<MenuPalette> palette) : ToolStripRenderer
{
    private MenuPalette P => palette();

    protected override void Initialize(ToolStrip toolStrip)
    {
        base.Initialize(toolStrip);
        toolStrip.BackColor = P.Background;
        toolStrip.ForeColor = P.Text;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(P.Background);

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        // Ramkę i zaokrąglenie rysuje DWM (FluentMenu.ApplyWindowStyle).
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item is DeviceCardItem or HeaderItem or UpdateBannerItem)
            return;
        double hover = Hover.Of(e.Item);
        if (hover <= 0)
            return;
        float s = MenuGrid.Scale(e.Item);
        float left = MenuGrid.X(e.Item, MenuGrid.Edge), right = MenuGrid.Right(e.Item, MenuGrid.Edge);
        var r = new RectangleF(left, 1 * s, right - left, e.Item.Height - 2 * s);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        FluentMenu.FillRounded(e.Graphics, Anim.Blend(P.Background, P.Hover, hover), r, MenuGrid.Radius * s);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? P.Disabled
            : e.Text == e.Item.Text ? P.Text
            : P.Secondary; // tekst „skrótu” – wartość po prawej, np. „1 minuta”
        // Tekst na całą wysokość wiersza i wyśrodkowany w pionie – WinForms domyślnie
        // przykleja go do góry obszaru tekstu, przez co był wyżej niż ikony i przełączniki.
        e.TextFormat = (e.TextFormat & ~(TextFormatFlags.Top | TextFormatFlags.Bottom))
                       | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var tr = e.TextRectangle;
        tr = new Rectangle(tr.X, 0, tr.Width, e.Item.Height);

        // Menu główne nie ma marginesu ikon (żeby karty mogły zająć całą szerokość) –
        // ikonę rysujemy sami na siatce, a tekst zaczyna się w kolumnie MenuGrid.Text.
        if (e.Text == e.Item.Text && FluentMenu.GlyphFor(e.Item) is { } glyph)
        {
            int gx = (int)Math.Round(MenuGrid.X(e.Item, MenuGrid.Content));
            e.Graphics.DrawImage(glyph, gx, (e.Item.Height - glyph.Height) / 2, glyph.Width, glyph.Height);
            int tx = (int)Math.Round(MenuGrid.X(e.Item, MenuGrid.Text));
            tr = new Rectangle(tx, 0, Math.Max(0, tr.Right - tx), e.Item.Height);
        }
        e.TextRectangle = tr;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        float s = MenuGrid.Scale(e.Item);
        int y = e.Item.Height / 2;
        using var pen = new Pen(P.Separator, Math.Max(1f, s));
        e.Graphics.DrawLine(pen, MenuGrid.X(e.Item, MenuGrid.Edge + 4), y, MenuGrid.Right(e.Item, MenuGrid.Edge + 4), y);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        float s = e.Item?.Owner?.DeviceDpi / 96f ?? 1f;
        var r = e.ArrowRectangle;
        float d = 3.5f * s;
        float cx = e.Item is null ? r.X + r.Width / 2f : MenuGrid.Right(e.Item, MenuGrid.Content) - d / 2;
        float cy = r.Y + r.Height / 2f;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(e.Item?.Enabled == false ? P.Disabled : P.Secondary, 1.3f * s)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        // podmenu wysuwane w lewo → strzałka „<”
        bool left = e.Item is ToolStripDropDownItem { DropDownDirection: ToolStripDropDownDirection.Left
            or ToolStripDropDownDirection.AboveLeft or ToolStripDropDownDirection.BelowLeft };
        float k = left ? -1 : 1;
        e.Graphics.DrawLines(pen, [new PointF(cx - k * d / 2, cy - d), new PointF(cx + k * d / 2, cy), new PointF(cx - k * d / 2, cy + d)]);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        // Elementy jednokrotnego wyboru: znacznik ✓ (glif) w kolorze akcentu.
        if (e.Item is not RadioMenuItem radio)
            return;
        float s = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
        var r = e.ImageRectangle with { Y = 0, Height = e.Item.Height }; // na środku wiersza, równo z tekstem
        using var font = new Font(Glyphs.Family, 11f * s, GraphicsUnit.Pixel);
        var back = Anim.Blend(P.Background, P.Hover, Hover.Of(radio));
        TextRenderer.DrawText(e.Graphics, Glyphs.Check, font, r, Anim.Blend(back, P.AccentText, radio.CheckShown),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
    {
        if (e.Image is null)
            return;
        // Obrazki są już przygotowane w docelowym rozmiarze (glify / podgląd ikony) – bez skalowania.
        var r = e.ImageRectangle;
        e.Graphics.DrawImage(e.Image, r.X + (r.Width - e.Image.Width) / 2, r.Y + (r.Height - e.Image.Height) / 2,
            e.Image.Width, e.Image.Height);
    }
}

/// <summary>Pozycja menu z ikoną-glifem i przełącznikiem (switch) po prawej, jak w ustawieniach Windows 11.</summary>
public sealed class ToggleMenuItem : ToolStripMenuItem
{
    private readonly Func<MenuPalette> _palette;

    public ToggleMenuItem(string text, string glyph, Func<MenuPalette> palette, EventHandler onClick) : base(text)
    {
        _palette = palette;
        Glyph = glyph;
        Click += onClick;
        AccessibleRole = AccessibleRole.CheckButton;
        // Menu liczy szerokość z tekstu i „skrótu” – niewidoczne spacje rezerwują miejsce na przełącznik.
        ShortcutKeyDisplayString = "      ";
        ShowShortcutKeys = true;
    }

    public string Glyph { get; }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool On
    {
        get => Checked;
        set
        {
            bool changed = Checked != value;
            Checked = value;
            AccessibleDescription = value ? L.On : L.OffSwitch;
            double from = _pos, to = value ? 1 : 0;
            _anim?.Dispose();
            if (changed && Owner is { Visible: true })
                _anim = Anim.Run(160, t => { _pos = from + (to - from) * t; Invalidate(); });   // gałka przesuwa się płynnie
            else
            {
                _pos = to;
                Invalidate();
            }
        }
    }

    /// <summary>Położenie gałki 0 (wył.) … 1 (wł.) – animowane.</summary>
    private double _pos;
    private IDisposable? _anim;

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var p = _palette();
        float s = S;
        float w = 32 * s, h = 16 * s;
        float x = MenuGrid.Right(this, MenuGrid.Content) - w, y = (Height - h) / 2f;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF(x, y, w, h);
        double t = _pos;
        var offColor = Enabled ? p.Secondary : Color.FromArgb(110, p.Disabled);
        var onColor = Enabled ? p.Accent : p.Disabled;
        // tło: kontur (wył.) płynnie zalewa się kolorem (wł.)
        if (t > 0)
            FluentMenu.FillRounded(g, Color.FromArgb((int)(255 * t), onColor), track, h / 2);
        if (t < 1)
        {
            using var pen = new Pen(Color.FromArgb((int)(255 * (1 - t)), offColor), Math.Max(1f, s));
            using var path = FluentMenu.RoundedPath(new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1), (h - 1) / 2);
            g.DrawPath(pen, path);
        }
        // gałka: przesuwa się, lekko rośnie i zmienia kolor
        float knob = (float)(8 + 2 * t) * s;
        float cx = (float)(x + h / 2 + (w - h) * t);
        var knobOn = Theme.InkOn(onColor);
        using (var kb = new SolidBrush(Anim.Blend(offColor, knobOn, t)))
            g.FillEllipse(kb, cx - knob / 2, y + (h - knob) / 2, knob, knob);
    }
}

/// <summary>Pozycja jednokrotnego wyboru (✓ przy aktywnej opcji).</summary>
public sealed class RadioMenuItem : ToolStripMenuItem
{
    public RadioMenuItem(string text, object tag, EventHandler onClick) : base(text)
    {
        Tag = tag;
        Click += onClick;
        AccessibleRole = AccessibleRole.RadioButton;
    }

    /// <summary>Widoczność znacznika ✓ 0…1 – po wyborze opcji pojawia się płynnie.</summary>
    internal double CheckShown { get; private set; } = 1;
    private IDisposable? _anim;

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        _anim?.Dispose();
        CheckShown = 1;
        if (Checked && Owner is { Visible: true })
            _anim = Anim.Run(160, t => { CheckShown = t; Invalidate(); });
    }
}

/// <summary>Nagłówek menu: nazwa i wersja aplikacji oraz czas ostatniego odczytu.</summary>
/// <remarks>
/// Pozycja menu (ToolStripMenuItem), a nie zwykły ToolStripItem: WinForms rozciąga pozycje menu na całą
/// szerokość, a szerokość menu liczy z ich tekstów – dzięki temu nagłówek i karty zawsze kończą się równo
/// z krawędzią i nie mogą poszerzać menu (własne elementy powodowały, że menu rosło przy każdym układzie).
/// </remarks>
public sealed class HeaderItem : ToolStripMenuItem
{
    private readonly Func<MenuPalette> _palette;

    public HeaderItem(Func<MenuPalette> palette) : base(L.AppName)
    {
        _palette = palette;
        Enabled = false;
        // miejsce na „odczyt 13:36” po prawej
        ShortcutKeyDisplayString = "      ";
        ShowShortcutKeys = true;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string RightText { get; set; } = "";

    /// <summary>Numer wersji – drobnym, wyszarzonym tekstem obok nazwy.</summary>
    private static readonly string Version = Updater.CurrentVersion.ToString();

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    public override Size GetPreferredSize(Size constrainingSize) => new(base.GetPreferredSize(constrainingSize).Width, (int)(34 * S));

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = _palette();
        float s = S;
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var glyph = new Font(Glyphs.Family, 14f * s, GraphicsUnit.Pixel);
        using var title = FluentMenu.Semibold(13.5f * s);
        using var small = new Font(FluentMenu.UiFamily, 11.5f * s, GraphicsUnit.Pixel);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int gx = (int)Math.Round(MenuGrid.X(this, MenuGrid.Content)), tx = (int)Math.Round(MenuGrid.X(this, MenuGrid.Text));
        TextRenderer.DrawText(g, Glyphs.Battery, glyph, new Rectangle(gx, 0, (int)(18 * s), Height), p.AccentText, flags);
        TextRenderer.DrawText(g, Text, title, new Rectangle(tx, 0, Width, Height), p.Text, flags);
        int vx = tx + TextRenderer.MeasureText(g, Text, title, Size.Empty, flags).Width + (int)(6 * s);
        TextRenderer.DrawText(g, Version, small, new Rectangle(vx, 0, Width, Height), p.Disabled, flags);
        var rs = TextRenderer.MeasureText(g, RightText, small, Size.Empty, TextFormatFlags.NoPadding);
        int rx = (int)Math.Round(MenuGrid.Right(this, MenuGrid.Content)) - rs.Width;
        TextRenderer.DrawText(g, RightText, small, new Rectangle(rx, 0, rs.Width + 2, Height), p.Secondary, flags);
    }
}

/// <summary>Baner „dostępna nowa wersja” na górze menu – zielona karta, pokazuje też postęp pobierania.</summary>
public sealed class UpdateBannerItem : ToolStripMenuItem
{
    private readonly Func<MenuPalette> _palette;

    public UpdateBannerItem(Func<MenuPalette> palette) : base("")
    {
        _palette = palette;
        AccessibleRole = AccessibleRole.PushButton;
    }

    /// <summary>0–100 podczas pobierania, null – bez paska postępu.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int? Progress { get; set; }

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    public override Size GetPreferredSize(Size constrainingSize) =>
        new(base.GetPreferredSize(constrainingSize).Width, (int)(44 * S));

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = _palette();
        float s = S;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        float l = MenuGrid.X(this, MenuGrid.Edge), r = MenuGrid.Right(this, MenuGrid.Edge);
        var card = new RectangleF(l, 3 * s, r - l, Height - 6 * s);
        var fill = Anim.Blend(p.Accent, Color.White, 0.16 * Hover.Of(this));
        FluentMenu.FillRounded(g, fill, card, MenuGrid.CardRadius * s);
        if (Progress is int pr)
        {
            using var shade = new SolidBrush(Color.FromArgb(70, 0, 0, 0));
            using var clip = FluentMenu.RoundedPath(card, MenuGrid.CardRadius * s);
            var old = g.Clip;
            g.SetClip(clip, CombineMode.Intersect);
            g.FillRectangle(shade, card.X + card.Width * pr / 100f, card.Y, card.Width, card.Height);
            g.Clip = old;
        }
        var ink = Theme.InkOn(p.Accent);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        using var glyph = new Font(Glyphs.Family, 15f * s, GraphicsUnit.Pixel);
        using var font = FluentMenu.Semibold(13f * s);
        int gx = (int)Math.Round(MenuGrid.X(this, MenuGrid.Content));
        TextRenderer.DrawText(g, "", glyph, new Rectangle(gx, (int)card.Y, (int)(20 * s), (int)card.Height), ink, flags);
        int tx = (int)Math.Round(MenuGrid.X(this, MenuGrid.Text));
        TextRenderer.DrawText(g, Text, font, new Rectangle(tx, (int)card.Y, (int)(card.Right - tx - 10 * s), (int)card.Height), ink, flags);
    }
}

/// <summary>Karta urządzenia: symbol, nazwa, stan słownie, procent i pasek poziomu.</summary>
public sealed class DeviceCardItem : ToolStripMenuItem
{
    private readonly DeviceSlot _slot;
    private readonly Func<MenuPalette> _palette;

    // Tekst pozycji służy tylko do wyliczenia szerokości menu (rysujemy sami): nazwa + zapas na pogrubienie
    // i kółko z ikoną, żeby długie nazwy (np. „Logitech G Pro X Superlight 2”) mieściły się bez ucinania.
    public DeviceCardItem(DeviceSlot slot, Func<MenuPalette> palette, EventHandler onClick)
        : base(slot.Name + "    ")
    {
        // szerokość menu liczona z tekstu: nazwa + kolumna ikony (pusty obraz) + miejsce na procent
        ShortcutKeyDisplayString = "     ";
        ShowShortcutKeys = true;
        _slot = slot;
        _palette = palette;
        Click += onClick;
        AccessibleRole = AccessibleRole.StaticText;
        ToolTipText = L.ClickToRefresh;
    }

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    public override Size GetPreferredSize(Size constrainingSize) => new(base.GetPreferredSize(constrainingSize).Width, (int)(62 * S));

    /// <summary>Wyświetlany poziom paska (animowany do rzeczywistego).</summary>
    private double _shown;
    private IDisposable? _barAnim;

    /// <summary>Pasek rośnie od zera do poziomu baterii – przy każdym otwarciu menu.</summary>
    public void AnimateIn()
    {
        int target = (_slot.Online ? _slot.Reading.Percent : _slot.LastKnownPercent) ?? 0;
        _barAnim?.Dispose();
        _barAnim = Anim.Run(450, t => { _shown = target * t; Invalidate(); });
        RunSheen();
    }

    // ── ładowanie: delikatny błysk przesuwa się po pasku, dopóki menu jest otwarte ──
    private double _sheen = -1;
    private IDisposable? _sheenAnim;

    private void RunSheen()
    {
        _sheenAnim?.Dispose();
        _sheen = -1;
        if (Anim.Enabled && _slot.Online && _slot.Reading.Charging && Owner is { Visible: true })
            _sheenAnim = Anim.Run(2200, t => { _sheen = t; Invalidate(); }, RunSheen, linear: true);
    }

    public void Refresh()
    {
        int target = (_slot.Online ? _slot.Reading.Percent : _slot.LastKnownPercent) ?? 0;
        if (Math.Abs(_shown - target) > 0.5 && Owner is { Visible: true })
        {
            double from = _shown;
            _barAnim?.Dispose();
            _barAnim = Anim.Run(450, t => { _shown = from + (target - from) * t; Invalidate(); });
        }
        else if (Owner is not { Visible: true })
            _shown = target;
        if (_sheen < 0)
            RunSheen();
        ToolTipText = L.ClickToRefresh;
        AccessibleName = $"{_slot.KindLabel}: {_slot.Name}, {_slot.StatusText}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = _palette();
        float s = S;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Karta: delikatnie wyróżnione tło, przy najechaniu mocniej.
        float cl = MenuGrid.X(this, MenuGrid.Edge), cr = MenuGrid.Right(this, MenuGrid.Edge);
        var card = new RectangleF(cl, 2 * s, cr - cl, Height - 4 * s);
        FluentMenu.FillRounded(g, Anim.Blend(p.Background, p.Hover, 0.4 + 0.5 * Hover.Of(this)), card, MenuGrid.CardRadius * s);
        using (var edge = new Pen(p.Separator, Math.Max(1f, s)))
        using (var outline = FluentMenu.RoundedPath(RectangleF.Inflate(card, -0.5f * s, -0.5f * s), (MenuGrid.CardRadius - 0.5f) * s))
            g.DrawPath(edge, outline);

        var reading = _slot.Reading;
        bool online = reading.State == DeviceState.Online;
        int? pct = online ? reading.Percent : _slot.LastKnownPercent;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        // Symbol urządzenia w zabarwionym kafelku
        float cs = 34 * s;
        var badge = new RectangleF(MenuGrid.X(this, MenuGrid.Content), card.Y + (card.Height - cs) / 2, cs, cs);
        DeviceVisuals.DrawBadge(g, _slot, badge, p);

        float textX = badge.Right + 12 * s;
        float right = MenuGrid.Right(this, MenuGrid.Content + 2);
        var f = CardFonts.ForMenu(s);

        // Procent (+ glif błyskawicy przy ładowaniu – nie tylko kolor)
        float pctX = DeviceVisuals.DrawPercent(g, _slot.PercentText, f, right, card.Y + 7 * s, DeviceVisuals.PercentColor(_slot, p));
        if (online && reading.Charging)
        {
            TextRenderer.DrawText(g, Glyphs.Bolt, f.Bolt, new Point((int)(pctX - 16 * s), (int)(card.Y + 15 * s)), p.AccentText, flags);
            pctX -= 18 * s;
        }

        // Nazwa i stan
        var nameRect = new Rectangle((int)textX, (int)(card.Y + 8 * s), (int)(pctX - textX - 6 * s), (int)(18 * s));
        TextRenderer.DrawText(g, _slot.Name, f.Name, nameRect, p.Text, flags | TextFormatFlags.EndEllipsis);
        var subRect = new Rectangle((int)textX, (int)(card.Y + 26 * s), (int)(right - textX), (int)(16 * s));
        TextRenderer.DrawText(g, _slot.ShortStatus, f.Sub, subRect, p.Secondary, flags | TextFormatFlags.EndEllipsis);

        // Pasek
        var bar = new RectangleF(textX, card.Bottom - 12 * s, right - textX, 5 * s);
        DeviceVisuals.DrawBar(g, bar, pct is > 0 ? _shown : 0, DeviceVisuals.LevelColor(_slot, p), p.Track, _sheen);
    }
}

/// <summary>
/// Jedna siatka dla całego menu (w px przy 100% skalowania). Dzięki niej tło pozycji, karty, separatory,
/// ikony, tekst i elementy po prawej (przełączniki, strzałki, procenty) zaczynają się i kończą w tych samych miejscach.
/// </summary>
public static class MenuGrid
{
    /// <summary>Odstęp tła pozycji / kart / separatorów od krawędzi menu.</summary>
    public const float Edge = 8;
    /// <summary>Odstęp treści (ikona po lewej, przełącznik / strzałka / procent po prawej) od krawędzi menu.</summary>
    public const float Content = 16;
    /// <summary>Początek tekstu pozycji z ikoną.</summary>
    public const float Text = 44;
    public const float Radius = 6;
    /// <summary>Zaokrąglenie kart urządzeń i banera.</summary>
    public const float CardRadius = 8;

    public static float Scale(ToolStripItem item) => (item.Owner?.DeviceDpi ?? 96) / 96f;


    /// <summary>Szerokość menu (pozycje WinForms bywają o 1–2 px węższe / przesunięte – liczymy od menu).</summary>
    public static float OwnerWidth(ToolStripItem item) => item.Owner?.ClientSize.Width ?? item.Width;

    /// <summary>Współrzędna X w układzie pozycji dla punktu położonego <paramref name="fromLeft"/> od lewej krawędzi menu.</summary>
    public static float X(ToolStripItem item, float fromLeft) => fromLeft * Scale(item) - item.Bounds.X;

    /// <summary>Współrzędna X w układzie pozycji dla punktu położonego <paramref name="fromRight"/> od prawej krawędzi menu.</summary>
    public static float Right(ToolStripItem item, float fromRight) => OwnerWidth(item) - fromRight * Scale(item) - item.Bounds.X;
}

public static class FluentMenu
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripItem, Image> Glyphs_ = new();

    /// <summary>Glif pozycji w menu bez marginesu ikon (rysowany przez renderer obok tekstu).</summary>
    public static Image? GlyphFor(ToolStripItem item) => Glyphs_.TryGetValue(item, out var img) ? img : null;

    public static void SetGlyph(ToolStripItem item, Image? image)
    {
        if (Glyphs_.TryGetValue(item, out var old))
        {
            Glyphs_.Remove(item);
            old.Dispose();
        }
        if (image is not null)
            Glyphs_.Add(item, image);
    }

    private static string? _uiFamily;

    /// <summary>Segoe UI Variable (Windows 11) lub Segoe UI.</summary>
    public static string UiFamily => _uiFamily ??=
        TrayIconRenderer.TryFamily("Segoe UI Variable Text") is { } f ? f.Name : "Segoe UI";

    private static string? _semibold, _semiboldDisplay;

    /// <summary>Półgruba czcionka interfejsu; <paramref name="display"/> – krój do dużych liczb.</summary>
    public static Font Semibold(float px, bool display = false)
    {
        static string Find(params string[] names) => names.FirstOrDefault(n => TrayIconRenderer.TryFamily(n) is not null) ?? "";
        string family = display
            ? _semiboldDisplay ??= Find("Segoe UI Variable Display Semib", "Segoe UI Semibold")
            : _semibold ??= Find("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
        return family == "" ? new Font(UiFamily, px, FontStyle.Bold, GraphicsUnit.Pixel) : new Font(family, px, GraphicsUnit.Pixel);
    }

    public static GraphicsPath RoundedPath(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, Color color, RectangleF r, float radius)
    {
        using var path = RoundedPath(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    /// <summary>Glif jako obrazek do pozycji menu.</summary>
    public static Bitmap GlyphImage(string glyph, Color color, int px)
    {
        var bmp = new Bitmap(px, px);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var font = new Font(Glyphs.Family, px * 0.85f, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph, font, brush, new RectangleF(0, 0, px, px), sf);
        return bmp;
    }

    /// <summary>Zaokrąglone rogi i kolor ramki okna menu (Windows 11; na Windows 10 ignorowane).</summary>
    public static void ApplyWindowStyle(ToolStripDropDown dropDown, MenuPalette p)
    {
        if (!dropDown.IsHandleCreated)
            return;
        int corner = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(dropDown.Handle, 33, ref corner, sizeof(int));
        int border = ColorTranslator.ToWin32(p.Border);
        DwmSetWindowAttribute(dropDown.Handle, 34, ref border, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
