using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using TrackerBaterii.Devices;

namespace TrackerBaterii.UI;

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
        Background: Color.FromArgb(0x2B, 0x2B, 0x2B),
        Border: Color.FromArgb(0x45, 0x45, 0x45),
        Hover: Color.FromArgb(0x3A, 0x3A, 0x3A),
        Text: Color.FromArgb(0xFF, 0xFF, 0xFF),
        Secondary: Color.FromArgb(0xC8, 0xC8, 0xC8),   // ~10:1 na tle
        Disabled: Color.FromArgb(0x8C, 0x8C, 0x8C),
        Separator: Color.FromArgb(0x40, 0x40, 0x40),
        Track: Color.FromArgb(0x48, 0x48, 0x48),
        Accent: Color.FromArgb(0x3D, 0xD6, 0x8C),
        AccentText: Color.FromArgb(0x3D, 0xD6, 0x8C),   // ~8:1
        Warning: Color.FromArgb(0xFF, 0xB0, 0x20),
        Danger: Color.FromArgb(0xFF, 0x6B, 0x6B));

    public static MenuPalette LightTheme { get; } = new(true,
        Background: Color.FromArgb(0xF9, 0xF9, 0xF9),
        Border: Color.FromArgb(0xD6, 0xD6, 0xD6),
        Hover: Color.FromArgb(0xEA, 0xEA, 0xEA),
        Text: Color.FromArgb(0x1A, 0x1A, 0x1A),
        Secondary: Color.FromArgb(0x5A, 0x5A, 0x5A),   // ~6.6:1
        Disabled: Color.FromArgb(0x8A, 0x8A, 0x8A),
        Separator: Color.FromArgb(0xE3, 0xE3, 0xE3),
        Track: Color.FromArgb(0xDC, 0xDC, 0xDC),
        Accent: Color.FromArgb(0x12, 0xA1, 0x50),
        AccentText: Color.FromArgb(0x0E, 0x6E, 0x37),   // ~6:1
        Warning: Color.FromArgb(0xC2, 0x6A, 0x00),
        Danger: Color.FromArgb(0xC4, 0x2B, 0x1C));

    public static MenuPalette Current => Theme.LightTaskbar ? LightTheme : Dark;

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
        if (e.Item is DeviceCardItem or HeaderItem)
            return;
        if (!e.Item.Selected || !e.Item.Enabled)
            return;
        float s = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
        var r = new RectangleF(4 * s, 1 * s, e.Item.Width - 8 * s, e.Item.Height - 2 * s);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        FluentMenu.FillRounded(e.Graphics, P.Hover, r, 4 * s);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? P.Disabled
            : e.Text == e.Item.Text ? P.Text
            : P.Secondary; // tekst „skrótu” – wartość po prawej, np. „1 minuta”
        e.TextFormat |= TextFormatFlags.NoPrefix;

        // Menu główne nie ma marginesu ikon (żeby karty mogły zająć całą szerokość) –
        // glif rysujemy sami, a tekst przesuwamy w prawo.
        if (e.Text == e.Item.Text && FluentMenu.GlyphFor(e.Item) is { } glyph)
        {
            float s = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
            int gx = (int)(14 * s);
            e.Graphics.DrawImage(glyph, gx, (e.Item.Height - glyph.Height) / 2, glyph.Width, glyph.Height);
            var r = e.TextRectangle;
            int shift = gx + glyph.Width + (int)(12 * s) - r.X;
            e.TextRectangle = new Rectangle(r.X + shift, r.Y, r.Width, r.Height);
        }
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        float s = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
        int y = e.Item.Height / 2;
        using var pen = new Pen(P.Separator, Math.Max(1f, s));
        e.Graphics.DrawLine(pen, 12 * s, y, e.Item.Width - 12 * s, y);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        float s = e.Item?.Owner?.DeviceDpi / 96f ?? 1f;
        var r = e.ArrowRectangle;
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, d = 3.5f * s;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(e.Item?.Enabled == false ? P.Disabled : P.Secondary, 1.3f * s)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        e.Graphics.DrawLines(pen, [new PointF(cx - d / 2, cy - d), new PointF(cx + d / 2, cy), new PointF(cx - d / 2, cy + d)]);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        // Elementy jednokrotnego wyboru: znacznik ✓ (glif) w kolorze akcentu.
        if (e.Item is not RadioMenuItem)
            return;
        float s = e.Item.Owner?.DeviceDpi / 96f ?? 1f;
        var r = e.ImageRectangle;
        using var font = new Font(Glyphs.Family, 11f * s, GraphicsUnit.Pixel);
        TextRenderer.DrawText(e.Graphics, Glyphs.Check, font, r, P.AccentText,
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
            Checked = value;
            AccessibleDescription = value ? "włączone" : "wyłączone";
            Invalidate();
        }
    }

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var p = _palette();
        float s = S;
        float w = 32 * s, h = 16 * s;
        float x = Width - w - 14 * s, y = (Height - h) / 2f;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF(x, y, w, h);
        float knob = On ? 10 * s : 8 * s;
        if (On)
        {
            FluentMenu.FillRounded(g, Enabled ? p.Accent : p.Disabled, track, h / 2);
            using var kb = new SolidBrush(p.Light ? Color.White : Color.FromArgb(0x1A, 0x1A, 0x1A));
            g.FillEllipse(kb, x + w - h / 2 - knob / 2, y + (h - knob) / 2, knob, knob);
        }
        else
        {
            var c = Enabled ? p.Secondary : Color.FromArgb(110, p.Disabled);
            using var pen = new Pen(c, Math.Max(1f, s));
            using var path = FluentMenu.RoundedPath(new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1), (h - 1) / 2);
            g.DrawPath(pen, path);
            using var kb = new SolidBrush(c);
            g.FillEllipse(kb, x + h / 2 - knob / 2, y + (h - knob) / 2, knob, knob);
        }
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
}

/// <summary>Nagłówek menu: nazwa aplikacji i czas ostatniego odczytu.</summary>
public sealed class HeaderItem : ToolStripItem
{
    private readonly Func<MenuPalette> _palette;

    public HeaderItem(Func<MenuPalette> palette) : base("Tracker Baterii", null, null)
    {
        _palette = palette;
        Enabled = false;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string RightText { get; set; } = "";

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    public override Size GetPreferredSize(Size constrainingSize) => new((int)(300 * S), (int)(34 * S));

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = _palette();
        float s = S;
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var glyph = new Font(Glyphs.Family, 14f * s, GraphicsUnit.Pixel);
        using var title = new Font(FluentMenu.UiFamily, 13f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font(FluentMenu.UiFamily, 11.5f * s, GraphicsUnit.Pixel);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, Glyphs.Battery, glyph, new Rectangle((int)(14 * s), 0, (int)(18 * s), Height), p.AccentText, flags);
        TextRenderer.DrawText(g, Text, title, new Rectangle((int)(38 * s), 0, Width, Height), p.Text, flags);
        var rs = TextRenderer.MeasureText(g, RightText, small, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, RightText, small, new Rectangle(Width - rs.Width - (int)(14 * s), 0, rs.Width + 2, Height), p.Secondary, flags);
    }
}

/// <summary>Karta urządzenia: symbol, nazwa, stan słownie, procent i pasek poziomu.</summary>
public sealed class DeviceCardItem : ToolStripItem
{
    private readonly DeviceSlot _slot;
    private readonly Func<MenuPalette> _palette;

    public DeviceCardItem(DeviceSlot slot, Func<MenuPalette> palette, EventHandler onClick) : base(slot.Name, null, null)
    {
        _slot = slot;
        _palette = palette;
        Click += onClick;
        AccessibleRole = AccessibleRole.StaticText;
        ToolTipText = "Kliknij, aby odświeżyć";
    }

    private float S => (Owner?.DeviceDpi ?? 96) / 96f;

    public override Size GetPreferredSize(Size constrainingSize) => new((int)(300 * S), (int)(62 * S));

    public void Refresh()
    {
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
        var card = new RectangleF(6 * s, 2 * s, Width - 12 * s, Height - 4 * s);
        FluentMenu.FillRounded(g, Selected ? p.Hover : Blend(p.Background, p.Hover, 0.45f), card, 6 * s);

        var reading = _slot.Reading;
        bool online = reading.State == DeviceState.Online;
        int? pct = online ? reading.Percent : _slot.LastKnownPercent;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        // Symbol urządzenia w kółku
        float cs = 34 * s;
        var circle = new RectangleF(card.X + 10 * s, card.Y + (card.Height - cs) / 2, cs, cs);
        using (var cb = new SolidBrush(p.Background))
            g.FillEllipse(cb, circle);
        using (var gf = new Font(Glyphs.Family, 17f * s, GraphicsUnit.Pixel))
        {
            string glyph = _slot.Provider.Kind == DeviceKind.Mouse ? Glyphs.Mouse : Glyphs.Headset;
            TextRenderer.DrawText(g, glyph, gf, Rectangle.Round(circle), online ? p.Text : p.Disabled,
                flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        float textX = circle.Right + 10 * s;
        float right = card.Right - 12 * s;

        // Procent (+ glif błyskawicy przy ładowaniu – nie tylko kolor)
        using var pctFont = new Font(FluentMenu.UiFamily, 20f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        string pctText = pct is int v ? $"{v}%" : "–";
        var pctSize = TextRenderer.MeasureText(g, pctText, pctFont, Size.Empty, flags);
        float pctX = right - pctSize.Width;
        Color pctColor = !online ? p.Disabled : reading.Charging ? p.AccentText : pct <= 15 ? p.Danger : p.Text;
        TextRenderer.DrawText(g, pctText, pctFont, new Point((int)pctX, (int)(card.Y + 9 * s)), pctColor, flags);
        if (online && reading.Charging)
        {
            using var bolt = new Font(Glyphs.Family, 13f * s, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, Glyphs.Bolt, bolt, new Point((int)(pctX - 16 * s), (int)(card.Y + 15 * s)), p.AccentText, flags);
            pctX -= 18 * s;
        }

        // Nazwa i stan
        using var nameFont = new Font(FluentMenu.UiFamily, 12.5f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        using var subFont = new Font(FluentMenu.UiFamily, 11.5f * s, GraphicsUnit.Pixel);
        var nameRect = new Rectangle((int)textX, (int)(card.Y + 9 * s), (int)(pctX - textX - 6 * s), (int)(17 * s));
        TextRenderer.DrawText(g, _slot.Name, nameFont, nameRect, p.Text, flags | TextFormatFlags.EndEllipsis);

        string sub = reading.State switch
        {
            DeviceState.Online when reading.Charging => $"{_slot.KindLabel} · ładowanie",
            DeviceState.Online when reading.Percent <= 15 => $"{_slot.KindLabel} · niski poziom",
            DeviceState.Online => _slot.KindLabel,
            DeviceState.Offline => _slot.LastSeen is null ? $"{_slot.KindLabel} · wyłączone" : $"{_slot.KindLabel} · wyłączone, ostatnio {_slot.LastSeenText}",
            _ => $"{_slot.KindLabel} · brak odbiornika",
        };
        var subRect = new Rectangle((int)textX, (int)(card.Y + 27 * s), (int)(right - textX), (int)(15 * s));
        TextRenderer.DrawText(g, sub, subFont, subRect, p.Secondary, flags | TextFormatFlags.EndEllipsis);

        // Pasek
        float barY = card.Bottom - 11 * s, barH = 4 * s, barW = right - textX;
        FluentMenu.FillRounded(g, p.Track, new RectangleF(textX, barY, barW, barH), barH / 2);
        if (pct is int lv && lv > 0)
        {
            var c = online ? p.Level(lv, reading.Charging) : p.Disabled;
            FluentMenu.FillRounded(g, c, new RectangleF(textX, barY, Math.Max(barH, barW * lv / 100f), barH), barH / 2);
        }
    }

    private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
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
        int corner = 3; // DWMWCP_ROUNDSMALL
        DwmSetWindowAttribute(dropDown.Handle, 33, ref corner, sizeof(int));
        int border = ColorTranslator.ToWin32(p.Border);
        DwmSetWindowAttribute(dropDown.Handle, 34, ref border, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
