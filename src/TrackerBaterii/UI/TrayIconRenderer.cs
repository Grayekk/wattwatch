using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TrackerBaterii.Devices;

namespace TrackerBaterii.UI;

/// <summary>Rysuje ikonę zasobnika: liczba procent / symbol urządzenia + pasek poziomu na dole.</summary>
public static class TrayIconRenderer
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    public static int IconSize => Math.Max(16, (int)Math.Round(16 * GetDpiForSystem() / 96.0));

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
            : reading.Charging ? (lightTaskbar ? Color.FromArgb(0x10, 0x8A, 0x4F) : Theme.LevelColor(100, true))
            : percent <= 15 ? Theme.LevelColor(percent.Value, false)
            : baseText;

        if (style != TrayIconStyle.Percent)
        {
            // Sylwetka urządzenia wypełniona jak bateria – bez osobnego paska.
            var fill = !online ? Color.FromArgb(150, 150, 150) : Theme.LevelColor(percent ?? 0, reading.Charging);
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
            var fill = online ? Theme.LevelColor(p, reading.Charging) : Color.FromArgb(150, 150, 150);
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

        if (kind == DeviceKind.Mouse)
        {
            var body = new RectangleF(3.5f, 0.5f, 9, 15);
            using var path = UI.FluentMenu.RoundedPath(body, 4.5f);
            FillLevel(g, path, body, percent, fill, empty);
            using var pen = new Pen(outline, 1.4f);
            g.DrawPath(pen, path);
            g.DrawLine(pen, 8f, 1f, 8f, 5.5f); // podział przycisków
        }
        else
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
        }
        g.Restore(state);
    }

    private static void FillLevel(Graphics g, GraphicsPath shape, RectangleF r, int percent, Color fill, Color empty)
    {
        using (var eb = new SolidBrush(empty))
            g.FillPath(eb, shape);
        if (percent <= 0)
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
    public const string Clock = "";
    public const string Bell = "";
    public const string Power = "";
    public const string Folder = "";
    public const string Close = "";
    public const string Check = "";
    public const string Battery = "";
    public const string Globe = "";

    private static FontFamily? _family;

    public static FontFamily Family => _family ??=
        TrayIconRenderer.TryFamily("Segoe Fluent Icons") ?? TrayIconRenderer.TryFamily("Segoe MDL2 Assets") ?? FontFamily.GenericSansSerif;

    public static string FamilyName => Family.Name;
}
