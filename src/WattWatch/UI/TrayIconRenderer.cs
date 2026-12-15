using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using WattWatch.Devices;

namespace WattWatch.UI;

/// <summary>Rysuje ikonę zasobnika: liczba procent / symbol urządzenia + pasek poziomu na dole.</summary>
public static class TrayIconRenderer
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    public static int IconSize => Math.Max(16, (int)Math.Round(16 * GetDpiForSystem() / 96.0));

    /// <summary>Logo WattWatch (błyskawica w ciemnym kafelku) w kolorze aplikacji – ostre w rozmiarze paska.</summary>
    public static Icon RenderLogo(Color accent)
    {
        int size = IconSize;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float u = size / 16f;
            g.ScaleTransform(u, u);
            using (var tile = UI.FluentMenu.RoundedPath(new RectangleF(0.5f, 0.5f, 15f, 15f), 4f))
            {
                using var bg = new SolidBrush(Color.FromArgb(0x1C, 0x1E, 0x24));
                g.FillPath(bg, tile);
                using var border = new Pen(accent, 0.9f);
                g.DrawPath(border, tile);
            }
            PointF[] bolt = [new(9.4f, 2.2f), new(4.3f, 9.0f), new(7.6f, 9.0f), new(6.4f, 13.8f), new(11.7f, 6.6f), new(8.4f, 6.6f)];
            using var fill = new SolidBrush(accent);
            g.FillPolygon(fill, bolt);
        }
        IntPtr h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }

    public static Icon Render(DeviceKind kind, BatteryReading reading, int? lastKnownPercent, bool lightTaskbar, TrayIconStyle style)
    {
        using var bmp = Draw(kind, reading, lastKnownPercent, lightTaskbar, style, IconSize);
        IntPtr h = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(h).Clone();
        }
        finally
        {
            DestroyIcon(h);
        }
    }

    public static Bitmap Draw(DeviceKind kind, BatteryReading reading, int? lastKnownPercent, bool lightTaskbar,
        TrayIconStyle style, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        bool online = reading.State == DeviceState.Online;
        int? percent = online ? reading.Percent : lastKnownPercent;
        string text = percent?.ToString() ?? "–";
        float u = size / 16f;

        Color baseText = lightTaskbar ? Color.FromArgb(20, 20, 20) : Color.White;
        Color textColor = !online
            ? Color.FromArgb(lightTaskbar ? 140 : 150, baseText)
            : reading.Charging ? Theme.AccentTextFor(lightTaskbar)
            : percent <= 15 ? Theme.LevelColor(percent.Value, false)
            : baseText;

        if (style != TrayIconStyle.Percent)
        {
            // Sylwetka urządzenia wypełniona jak bateria – bez osobnego paska.
            var fill = !online ? Color.FromArgb(150, 150, 150) : Theme.LevelColor(percent ?? 0, reading.Charging, lightTaskbar);
            // Niski poziom: czerwony cały kontur – sam pasek wypełnienia byłby za mały, by go zauważyć.
            var outline = !online ? Color.FromArgb(160, baseText)
                : !reading.Charging && percent <= 15 ? Theme.LevelColor(percent.Value, false)
                : baseText;
            DrawSilhouette(g, kind, percent ?? 0, fill, outline,
                Color.FromArgb(lightTaskbar ? 50 : 90, baseText), new RectangleF(0, 0, size, size));
            return bmp;
        }

        float barH = Math.Max(2f, MathF.Round(2 * u));
        float gap = Math.Max(1f, MathF.Round(u));
        float contentH = size - barH - gap;

        using (var brush = new SolidBrush(textColor))
        {
            float maxW = text.Length == 1 ? size * 0.6f : size;
            FillFitted(g, brush, text, NumberFamily, FontStyle.Bold, new RectangleF((size - maxW) / 2, 0, maxW, contentH));
        }

        // Pasek poziomu
        using (var trackBrush = new SolidBrush(Color.FromArgb(lightTaskbar ? 60 : 70, baseText)))
            g.FillRectangle(trackBrush, 0, size - barH, size, barH);
        if (percent is int p && p > 0)
        {
            var fill = online ? Theme.LevelColor(p, reading.Charging, lightTaskbar) : Color.FromArgb(150, 150, 150);
            using var fillBrush = new SolidBrush(fill);
            g.FillRectangle(fillBrush, 0, size - barH, Math.Max(1f, size * p / 100f), barH);
        }

        return bmp;
    }

    /// <summary>
    /// Pełna sylwetka myszy / słuchawek zaprojektowana pod 16 px (grube kontury, bez cienkich glifów).
    /// Wnętrze wypełnia się od dołu proporcjonalnie do poziomu baterii.
    /// </summary>
    public static void DrawSilhouette(Graphics g, DeviceKind kind, int percent, Color fill, Color outline, Color empty, RectangleF box)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.TranslateTransform(box.X, box.Y);
        float u = Math.Min(box.Width, box.Height) / 16f;
        g.ScaleTransform(u, u);
        g.TranslateTransform((box.Width / u - 16) / 2, (box.Height / u - 16) / 2);

        switch (kind)
        {
            case DeviceKind.Mouse:
            {
                var body = new RectangleF(3.5f, 0.5f, 9, 15);
                using var path = UI.FluentMenu.RoundedPath(body, 4.5f);
                FillLevel(g, path, body, percent, fill, empty);
                using var pen = new Pen(outline, 1.4f);
                g.DrawPath(pen, path);
                g.DrawLine(pen, 8f, 1f, 8f, 5.5f); // podział przycisków
                break;
            }
            case DeviceKind.Keyboard:
            {
                var body = new RectangleF(0.5f, 3.5f, 15, 9);
                using var path = UI.FluentMenu.RoundedPath(body, 1.6f);
                FillLevel(g, path, body, percent, fill, empty);
                using var pen = new Pen(outline, 1.3f);
                g.DrawPath(pen, path);
                using var keys = new SolidBrush(outline);
                for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 5; col++)
                        g.FillRectangle(keys, 2.4f + col * 2.4f, 5.4f + row * 2.3f, 1.3f, 1.2f);
                g.FillRectangle(keys, 4.5f, 10f, 7f, 1.2f); // spacja
                break;
            }
            case DeviceKind.Gamepad:
            {
                // kontroler w stylu Xbox: górna krawędź, dwa uchwyty, wcięcie pośrodku
                using var path = new GraphicsPath();
                path.AddBezier(4.5f, 3.5f, 6.5f, 3f, 9.5f, 3f, 11.5f, 3.5f);
                path.AddBezier(11.5f, 3.5f, 14.5f, 4f, 15.6f, 8f, 15.4f, 12.5f);
                path.AddBezier(15.4f, 12.5f, 15.2f, 14.8f, 12.6f, 15.2f, 11.6f, 13.2f);
                path.AddBezier(11.6f, 13.2f, 10.8f, 11.8f, 10f, 11f, 8f, 11f);
                path.AddBezier(8f, 11f, 6f, 11f, 5.2f, 11.8f, 4.4f, 13.2f);
                path.AddBezier(4.4f, 13.2f, 3.4f, 15.2f, 0.8f, 14.8f, 0.6f, 12.5f);
                path.AddBezier(0.6f, 12.5f, 0.4f, 8f, 1.5f, 4f, 4.5f, 3.5f);
                path.CloseFigure();
                FillLevel(g, path, new RectangleF(0.5f, 3f, 15f, 12.5f), percent, fill, empty);
                OutlineOf(g, path, outline, 1.3f);
                using var dots = new SolidBrush(outline);
                g.FillEllipse(dots, 3.3f, 5.6f, 2.4f, 2.4f);                 // gałka
                g.FillEllipse(dots, 10.6f, 5.1f, 1.5f, 1.5f);                // przyciski
                g.FillEllipse(dots, 12.0f, 6.5f, 1.5f, 1.5f);
                g.FillEllipse(dots, 9.2f, 6.5f, 1.5f, 1.5f);
                break;
            }
            case DeviceKind.Earbuds:
            {
                // dwie słuchawki douszne: główka + nóżka (lewa z nóżką po prawej, prawa – lustrzanie)
                foreach (var (x, mirror) in new[] { (0.5f, false), (9.5f, true) })
                {
                    using var bud = new GraphicsPath { FillMode = FillMode.Winding };
                    bud.AddEllipse(x, 1f, 6f, 6f);
                    bud.AddPath(UI.FluentMenu.RoundedPath(new RectangleF(mirror ? x + 0.5f : x + 3.5f, 4f, 2f, 11f), 1f), false);
                    FillLevel(g, bud, new RectangleF(x, 1f, 6f, 14f), percent, fill, empty);
                    OutlineOf(g, bud, outline, 1.2f);
                }
                break;
            }
            case (DeviceKind)(-1): // bateria – ikona zbiorcza WattWatch
            {
                var body = new RectangleF(3.5f, 2.5f, 9f, 13f);
                using var path = UI.FluentMenu.RoundedPath(body, 2f);
                FillLevel(g, path, body, percent, fill, empty);
                using var pen = new Pen(outline, 1.4f);
                g.DrawPath(pen, path);
                using var cap = new SolidBrush(outline);
                g.FillRectangle(cap, 6f, 0.5f, 4f, 2f);
                break;
            }
            default: // słuchawki
            {
                using (var band = new Pen(outline, 1.8f))
                    g.DrawArc(band, 1.5f, 1f, 13, 13, 180, 180);
                foreach (float x in new[] { 0.5f, 10.5f })
                {
                    var cup = new RectangleF(x, 7.5f, 5, 8);
                    using var path = UI.FluentMenu.RoundedPath(cup, 1.8f);
                    FillLevel(g, path, cup, percent, fill, empty);
                    using var pen = new Pen(outline, 1.2f);
                    g.DrawPath(pen, path);
                }
                break;
            }
        }
        g.Restore(state);
    }

    /// <summary>Sama bateria (ikona zbiorcza) – rysowana przez <see cref="DrawSilhouette"/>.</summary>
    public const DeviceKind BatteryShape = (DeviceKind)(-1);

    /// <summary>Kontur sumy kształtów (bez linii wewnętrznych tam, gdzie kształty się łączą).</summary>
    private static void OutlineOf(Graphics g, GraphicsPath path, Color color, float width)
    {
        using var pen = new Pen(color, width);
        using var widened = (GraphicsPath)path.Clone();
        widened.Widen(pen);
        using var ring = new Region(widened);
        ring.Exclude(path);
        using var b = new SolidBrush(color);
        g.FillRegion(b, ring);
    }

    /// <summary>Ikona rodzaju urządzenia do menu i widgetu: ten sam kształt co na pasku, sam kontur.</summary>
    public static void DrawKindIcon(Graphics g, DeviceKind kind, RectangleF box, Color color) =>
        DrawSilhouette(g, kind, 0, Color.Transparent, color, Color.Transparent, box);

    public static Bitmap KindImage(DeviceKind kind, Color color, int px)
    {
        var bmp = new Bitmap(px, px, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        DrawKindIcon(g, kind, new RectangleF(0, 0, px, px), color);
        return bmp;
    }

    private static void FillLevel(Graphics g, GraphicsPath shape, RectangleF r, int percent, Color fill, Color empty)
    {
        if (empty.A > 0)
        {
            using var eb = new SolidBrush(empty);
            g.FillPath(eb, shape);
        }
        if (percent <= 0 || fill.A == 0)
            return;
        float h = r.Height * Math.Clamp(percent, 0, 100) / 100f;
        var clip = g.Clip;
        g.SetClip(shape, CombineMode.Intersect);
        using (var fb = new SolidBrush(fill))
            g.FillRectangle(fb, r.X, r.Bottom - h, r.Width, h);
        g.Clip = clip;
    }

    /// <summary>Wypełnia tekst przeskalowany (proporcjonalnie) tak, by zajął jak najwięcej z prostokąta.</summary>
    private static void FillFitted(Graphics g, Brush brush, string text, FontFamily family, FontStyle style, RectangleF box)
    {
        using var path = new GraphicsPath();
        path.AddString(text, family, (int)style, 100f, PointF.Empty, StringFormat.GenericTypographic);
        var b = path.GetBounds();
        if (b.Width <= 0 || b.Height <= 0 || box.Width <= 0 || box.Height <= 0)
            return;
        float scale = Math.Min(box.Width / b.Width, box.Height / b.Height);
        using var m = new Matrix();
        m.Translate(-b.X, -b.Y, MatrixOrder.Append);
        m.Scale(scale, scale, MatrixOrder.Append);
        m.Translate(box.X + (box.Width - b.Width * scale) / 2f, box.Y + (box.Height - b.Height * scale) / 2f, MatrixOrder.Append);
        path.Transform(m);
        g.FillPath(brush, path);
    }

    private static FontFamily? _numberFamily;

    private static FontFamily NumberFamily => _numberFamily ??= TryFamily("Segoe UI") ?? FontFamily.GenericSansSerif;

    internal static FontFamily? TryFamily(string name)
    {
        try { return new FontFamily(name); }
        catch (ArgumentException) { return null; }
    }
}

/// <summary>Glify z czcionki Segoe Fluent Icons (Windows 11) / Segoe MDL2 Assets (Windows 10).</summary>
public static class Glyphs
{
    public const string Mouse = "";
    public const string Headset = "";
    public const string Bolt = "";
    public const string Refresh = "";
    public const string Widget = "";
    public const string Pin = "";
    public const string Palette = "";
    public const string Edit = "\uE70F";
    public const string Clock = "";
    public const string Bell = "";
    public const string Power = "";
    public const string Folder = "";
    public const string Close = "";
    public const string Check = "";
    public const string Battery = "";
    public const string Globe = "";
    public const string Keyboard = "";
    public const string Gamepad = "";
    public const string Devices = "";

    public static string For(WattWatch.Devices.DeviceKind kind) => kind switch
    {
        WattWatch.Devices.DeviceKind.Mouse => Mouse,
        WattWatch.Devices.DeviceKind.Keyboard => Keyboard,
        WattWatch.Devices.DeviceKind.Gamepad => Gamepad,
        _ => Headset,
    };

    private static FontFamily? _family;

    public static FontFamily Family => _family ??=
        TrayIconRenderer.TryFamily("Segoe Fluent Icons") ?? TrayIconRenderer.TryFamily("Segoe MDL2 Assets") ?? FontFamily.GenericSansSerif;

    public static string FamilyName => Family.Name;
}
