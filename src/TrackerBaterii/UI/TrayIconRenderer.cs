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

        float barH = Math.Max(2f, MathF.Round(2 * u));
        float gap = Math.Max(1f, MathF.Round(u));
        float contentH = size - barH - gap;
        string glyph = kind == DeviceKind.Mouse ? Glyphs.Mouse : Glyphs.Headset;

        using var brush = new SolidBrush(textColor);
        switch (style)
        {
            case TrayIconStyle.Symbol:
                FillFitted(g, brush, glyph, Glyphs.Family, FontStyle.Regular, new RectangleF(u, 0, size - 2 * u, contentH));
                break;

            case TrayIconStyle.PercentWithSymbol:
            {
                float symH = MathF.Round(5 * u);
                var symColor = Color.FromArgb(online ? 230 : 150, baseText);
                using var symBrush = new SolidBrush(symColor);
                FillFitted(g, symBrush, glyph, Glyphs.Family, FontStyle.Regular, new RectangleF(0, 0, size, symH));
                float maxW = text.Length == 1 ? size * 0.6f : size;
                FillFitted(g, brush, text, NumberFamily, FontStyle.Bold,
                    new RectangleF((size - maxW) / 2, symH + gap, maxW, contentH - symH - gap));
                break;
            }

            default:
            {
                float maxW = text.Length == 1 ? size * 0.6f : size;
                FillFitted(g, brush, text, NumberFamily, FontStyle.Bold, new RectangleF((size - maxW) / 2, 0, maxW, contentH));
                break;
            }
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

    private static FontFamily? _family;

    public static FontFamily Family => _family ??=
        TrayIconRenderer.TryFamily("Segoe Fluent Icons") ?? TrayIconRenderer.TryFamily("Segoe MDL2 Assets") ?? FontFamily.GenericSansSerif;

    public static string FamilyName => Family.Name;
}
