using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using TrackerBaterii.Devices;

namespace TrackerBaterii.UI;

/// <summary>Mały, przeciągalny widget na pulpicie z poziomami baterii.</summary>
public sealed class WidgetForm : Form
{
    private readonly IReadOnlyList<DeviceSlot> _slots;
    private readonly Settings _settings;
    private bool _light;

    public WidgetForm(IReadOnlyList<DeviceSlot> slots, Settings settings, ContextMenuStrip menu)
    {
        _slots = slots;
        _settings = settings;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = settings.WidgetTopMost;
        DoubleBuffered = true;
        ContextMenuStrip = menu;
        Text = "Tracker Baterii";
        AutoScaleMode = AutoScaleMode.None;

        ApplyTheme();
        ApplySize();
        PlaceInitially();

        MouseDown += OnDrag;
        Move += (_, _) => SaveLocation();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW – brak w Alt+Tab
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplySize();
        Invalidate();
    }

    public void ApplyTheme()
    {
        _light = Theme.LightApps;
        BackColor = _light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
        Invalidate();
    }

    public void SetTopMost(bool value) => TopMost = value;

    private float S => DeviceDpi / 96f;

    private void ApplySize() => ClientSize = new Size((int)(270 * S), (int)((16 + _slots.Count * 46) * S));

    private void PlaceInitially()
    {
        if (_settings.WidgetX is int x && _settings.WidgetY is int y)
        {
            var r = new Rectangle(x, y, Width, Height);
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(r)))
            {
                Location = new Point(x, y);
                return;
            }
        }
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
    }

    private void SaveLocation()
    {
        if (!IsHandleCreated || WindowState != FormWindowState.Normal)
            return;
        _settings.WidgetX = Left;
        _settings.WidgetY = Top;
    }

    private void OnDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1 /* WM_NCLBUTTONDOWN */, 0x2 /* HTCAPTION */, 0);
        _settings.Save();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color fg = _light ? Color.FromArgb(26, 26, 26) : Color.FromArgb(240, 240, 240);
        Color dim = _light ? Color.FromArgb(100, 100, 100) : Color.FromArgb(160, 160, 160);
        Color track = _light ? Color.FromArgb(220, 220, 220) : Color.FromArgb(60, 60, 60);

        using var glyphFont = new Font(GlyphFamily(), 16f * S, GraphicsUnit.Pixel);
        using var nameFont = new Font("Segoe UI", 12f * S, GraphicsUnit.Pixel);
        using var pctFont = new Font("Segoe UI Semibold", 18f * S, GraphicsUnit.Pixel);
        using var smallFont = new Font("Segoe UI", 11f * S, GraphicsUnit.Pixel);

        float pad = 14 * S;
        float rowH = 46 * S;
        float y = 8 * S;

        foreach (var slot in _slots)
        {
            var reading = slot.Reading;
            bool online = reading.State == DeviceState.Online;
            int? pct = online ? reading.Percent : slot.LastKnownPercent;

            // Ikona urządzenia (Segoe Fluent Icons / MDL2)
            string glyph = slot.Provider.Kind == DeviceKind.Mouse ? "" : "";
            TextRenderer.DrawText(g, glyph, glyphFont, new Rectangle((int)pad, (int)(y + 6 * S), (int)(22 * S), (int)(22 * S)),
                online ? fg : dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            float textX = pad + 32 * S;
            float rightEdge = ClientSize.Width - pad;

            // Procent
            string pctText = pct is int p ? $"{p}%" : "–";
            if (online && reading.Charging)
                pctText = "⚡" + pctText;
            var pctSize = TextRenderer.MeasureText(g, pctText, pctFont, Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, pctText, pctFont, new Point((int)(rightEdge - pctSize.Width), (int)(y + 2 * S)),
                online ? fg : dim, TextFormatFlags.NoPadding);

            // Nazwa + status
            string sub = reading.State switch
            {
                DeviceState.Online => reading.Charging ? "Ładowanie" : slot.KindLabel,
                DeviceState.Offline => slot.LastSeen is null ? "Uśpione / wyłączone" : $"Uśpione · ostatnio {slot.LastSeenText}",
                _ => slot.LastSeen is null ? "Nie podłączono" : $"Odbiornik odłączony · {slot.LastSeenText}",
            };
            var nameRect = new Rectangle((int)textX, (int)(y + 2 * S), (int)(rightEdge - pctSize.Width - textX - 6 * S), (int)(16 * S));
            TextRenderer.DrawText(g, slot.Name, nameFont, nameRect, fg, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, sub, smallFont, new Point((int)textX, (int)(y + 18 * S)), dim, TextFormatFlags.NoPadding);

            // Pasek
            float barY = y + 35 * S;
            float barW = rightEdge - textX;
            float barH = 4 * S;
            FillRounded(g, track, textX, barY, barW, barH);
            if (pct is int v && v > 0)
            {
                var c = online ? Theme.LevelColor(v, reading.Charging) : dim;
                FillRounded(g, c, textX, barY, Math.Max(barH, barW * v / 100f), barH);
            }

            y += rowH;
        }
    }

    private static void FillRounded(Graphics g, Color color, float x, float y, float w, float h)
    {
        using var path = new GraphicsPath();
        float r = h;
        path.AddArc(x, y, r, r, 90, 180);
        path.AddArc(x + w - r, y, r, r, 270, 180);
        path.CloseFigure();
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static string? _glyphFamily;

    private static string GlyphFamily()
    {
        if (_glyphFamily is null)
        {
            using var fonts = new InstalledFontCollection();
            _glyphFamily = fonts.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        }
        return _glyphFamily;
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
