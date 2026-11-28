using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TrackerBaterii.Devices;

namespace TrackerBaterii.UI;

/// <summary>Rysuje ikonę zasobnika z liczbą procent i paskiem poziomu na dole.</summary>
public static class TrayIconRenderer
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    public static int IconSize => Math.Max(16, (int)Math.Round(16 * GetDpiForSystem() / 96.0));

    public static Icon Render(BatteryReading reading, int? lastKnownPercent, bool lightTaskbar)
    {
        using var bmp = Draw(reading, lastKnownPercent, lightTaskbar, IconSize);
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

    public static Bitmap Draw(BatteryReading reading, int? lastKnownPercent, bool lightTaskbar, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        bool online = reading.State == DeviceState.Online;
        int? percent = online ? reading.Percent : lastKnownPercent;
        string text = percent?.ToString() ?? "–";

        Color baseText = lightTaskbar ? Color.FromArgb(20, 20, 20) : Color.White;
        Color textColor = !online
            ? Color.FromArgb(lightTaskbar ? 140 : 150, baseText)
            : reading.Charging ? (lightTaskbar ? Color.FromArgb(0x10, 0x8A, 0x4F) : Theme.LevelColor(100, true))
            : percent <= 15 ? Theme.LevelColor(percent.Value, false)
            : baseText;

        float barH = Math.Max(2f, MathF.Round(size / 7f));
        float gap = Math.Max(1f, MathF.Round(size / 16f));
        float textH = size - barH - gap;

        using (var path = new GraphicsPath())
        {
            var family = PickFamily();
            path.AddString(text, family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
            var b = path.GetBounds();
            if (b.Width > 0 && b.Height > 0)
            {
                // Jedna cyfra nie powinna być nienaturalnie szeroka.
                float maxW = text.Length == 1 ? size * 0.6f : size;
                float scale = Math.Min(maxW / b.Width, textH / b.Height);
                using var m = new Matrix();
                m.Translate(-b.X, -b.Y, MatrixOrder.Append);
                m.Scale(scale, scale, MatrixOrder.Append);
                m.Translate((size - b.Width * scale) / 2f, (textH - b.Height * scale) / 2f, MatrixOrder.Append);
                path.Transform(m);
                using var brush = new SolidBrush(textColor);
                g.FillPath(brush, path);
            }
        }

        // Pasek poziomu
        var track = Color.FromArgb(lightTaskbar ? 60 : 70, baseText);
        using (var trackBrush = new SolidBrush(track))
            g.FillRectangle(trackBrush, 0, size - barH, size, barH);
        if (percent is int p && p > 0)
        {
            var fill = online ? Theme.LevelColor(p, reading.Charging) : Color.FromArgb(150, 150, 150);
            using var fillBrush = new SolidBrush(fill);
            g.FillRectangle(fillBrush, 0, size - barH, Math.Max(1f, size * p / 100f), barH);
        }

        return bmp;
    }

    private static FontFamily? _family;

    private static FontFamily PickFamily()
    {
        if (_family is not null)
            return _family;
        foreach (var name in new[] { "Segoe UI", "Arial" })
        {
            try
            {
                _family = new FontFamily(name);
                return _family;
            }
            catch (ArgumentException) { }
        }
        _family = FontFamily.GenericSansSerif;
        return _family;
    }
}
