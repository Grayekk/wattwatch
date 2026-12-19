using System.Drawing.Drawing2D;

namespace WattWatch.UI;

/// <summary>Czcionki karty urządzenia – tworzone raz na skalę, a nie przy każdej klatce.</summary>
internal sealed class CardFonts(float s) : IDisposable
{
    public float Scale { get; } = s;
    public Font Bolt { get; } = new(Glyphs.Family, 13f * s, GraphicsUnit.Pixel);
    public Font Name { get; } = FluentMenu.Semibold(13f * s);
    public Font Sub { get; } = new(FluentMenu.UiFamily, 11.5f * s, GraphicsUnit.Pixel);
    public Font Pct { get; } = FluentMenu.Semibold(21f * s, display: true);
    public Font PctSign { get; } = FluentMenu.Semibold(12.5f * s);
    public Font Mini { get; } = FluentMenu.Semibold(15f * s);

    private static CardFonts? _menu;

    /// <summary>Wspólny zestaw dla kart w menu.</summary>
    public static CardFonts ForMenu(float s)
    {
        if (_menu is null || Math.Abs(_menu.Scale - s) > 0.01f)
        {
            _menu?.Dispose();
            _menu = new CardFonts(s);
        }
        return _menu;
    }

    public void Dispose()
    {
        Bolt.Dispose(); Name.Dispose(); Sub.Dispose(); Pct.Dispose(); PctSign.Dispose(); Mini.Dispose();
    }
}

/// <summary>Elementy wspólne dla karty w menu i wiersza widgetu: kafelek z ikoną, procent, pasek.</summary>
internal static class DeviceVisuals
{
    private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

    /// <summary>Kolor poziomu baterii; wyszarzony, gdy urządzenie jest wyłączone.</summary>
    public static Color LevelColor(DeviceSlot slot, MenuPalette p) =>
        slot.Online ? p.Level(slot.Reading.Percent ?? 100, slot.Reading.Charging) : p.Disabled;

    /// <summary>Zaokrąglony kafelek lekko zabarwiony kolorem poziomu, a w nim sylwetka urządzenia.</summary>
    public static void DrawBadge(Graphics g, DeviceSlot slot, RectangleF box, MenuPalette p)
    {
        float radius = box.Width * 0.3f;
        FluentMenu.FillRounded(g, p.Hover, box, radius);
        if (slot.Online)
            FluentMenu.FillRounded(g, Color.FromArgb(p.Light ? 34 : 40, LevelColor(slot, p)), box, radius);
        float inset = box.Width * 0.24f;
        TrayIconRenderer.DrawKindIcon(g, slot.Kind, RectangleF.Inflate(box, -inset, -inset), slot.Online ? p.Text : p.Disabled);
    }

    public static Color PercentColor(DeviceSlot slot, MenuPalette p) =>
        !slot.Online ? p.Disabled : slot.Reading.Charging ? p.AccentText : slot.Reading.Percent <= 15 ? p.Danger : p.Text;

    private static (string Number, string Sign) Split(string text) => text.EndsWith('%') ? (text[..^1], "%") : (text, "");

    /// <summary>Szerokość procentu: duża liczba + mały znak „%”.</summary>
    public static int MeasurePercent(string text, CardFonts f)
    {
        var (number, sign) = Split(text);
        int w = TextRenderer.MeasureText(number, f.Pct, Size.Empty, Flags).Width;
        return sign == "" ? w : w + SignGap(f) + TextRenderer.MeasureText(sign, f.PctSign, Size.Empty, Flags).Width;
    }

    private static int SignGap(CardFonts f) => Math.Max(1, (int)Math.Round(f.Scale));

    /// <summary>Procent wyrównany do prawej (<paramref name="right"/>); zwraca jego lewą krawędź.</summary>
    public static float DrawPercent(Graphics g, string text, CardFonts f, float right, float top, Color color)
    {
        var (number, sign) = Split(text);
        int x = (int)right - MeasurePercent(text, f), y = (int)top;
        TextRenderer.DrawText(g, number, f.Pct, new Point(x, y), color, Flags);
        if (sign != "")
        {
            int signX = x + TextRenderer.MeasureText(number, f.Pct, Size.Empty, Flags).Width + SignGap(f);
            int baseline = (int)Math.Round(Ascent(f.Pct) - Ascent(f.PctSign)); // obie części stoją na jednej linii
            TextRenderer.DrawText(g, sign, f.PctSign, new Point(signX, y + baseline), color, Flags);
        }
        return x;
    }

    private static float Ascent(Font f) =>
        f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style);

    /// <param name="shown">Wyświetlany poziom 0–100 (animowany).</param>
    /// <param name="sheen">Położenie delikatnego błysku 0…1 podczas ładowania; ujemne = bez błysku.</param>
    public static void DrawBar(Graphics g, RectangleF r, double shown, Color color, Color track, double sheen = -1)
    {
        FluentMenu.FillRounded(g, track, r, r.Height / 2);
        if (shown <= 0.01)
            return;
        var fill = r with { Width = Math.Max(r.Height, (float)(r.Width * Math.Min(shown, 100) / 100)) };
        using var path = FluentMenu.RoundedPath(fill, fill.Height / 2);
        // Pędzel odrobinę szerszy od paska, żeby gradient nie zaczął się od nowa na krawędzi.
        using (var brush = new LinearGradientBrush(RectangleF.Inflate(fill, 1, 1),
                   Anim.Blend(color, Color.FromArgb(color.A, track), 0.35), color, LinearGradientMode.Horizontal))
            g.FillPath(brush, path);
        if (sheen < 0)
            return;
        float w = Math.Max(fill.Height * 6, fill.Width * 0.35f);
        var band = new RectangleF(fill.X - w + (float)((fill.Width + w) * Math.Min(1, sheen * 1.5)), fill.Y, w, fill.Height);
        var state = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        using (var light = new LinearGradientBrush(RectangleF.Inflate(band, 1, 1), Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
        {
            light.InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(0, 255, 255, 255), Color.FromArgb(130, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)],
                Positions = [0, 0.5f, 1],
            };
            g.FillRectangle(light, band);
        }
        g.Restore(state);
    }
}
