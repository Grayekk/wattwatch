using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WattWatch.UI;

/// <summary>Małe okno do zmiany nazwy urządzenia – w kolorach menu (jasny / ciemny motyw).</summary>
public sealed class RenameDialog : Form
{
    private readonly TextBox _box;

    /// <summary>Nowa nazwa; pusta = przywróć oryginalną.</summary>
    public string Value => _box.Text.Trim();

    public RenameDialog(string current, string original)
    {
        var p = MenuPalette.Current;
        float s = DeviceDpi / 96f;
        int Px(float v) => (int)Math.Round(v * s);
        Text = L.RenameTitle;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        BackColor = p.Background;
        ForeColor = p.Text;
        Font = new Font(FluentMenu.UiFamily, 14f * s, GraphicsUnit.Pixel);
        AutoScaleMode = AutoScaleMode.None;

        int margin = Px(20), width = Px(380);
        var hint = new Label
        {
            Text = L.RenameHint(original),
            ForeColor = p.Secondary,
            AutoSize = true,
            MaximumSize = new Size(width, 0),
            Location = new Point(margin, Px(16)),
            UseMnemonic = false,
        };
        Controls.Add(hint);

        var fieldColor = p.Light ? Color.White : Anim.Blend(p.Background, Color.Black, 0.3);
        _box = new TextBox
        {
            Text = current,
            BackColor = fieldColor,
            ForeColor = p.Text,
            BorderStyle = BorderStyle.None,
            MaxLength = 60,
            AccessibleName = L.RenameTitle,
        };
        var field = new FluentField(_box, p, fieldColor, s) { Bounds = new Rectangle(margin, hint.Bottom + Px(12), width, Px(36)) };

        var ok = new FluentButton(p, s, primary: true) { Text = L.Ok, DialogResult = DialogResult.OK };
        var cancel = new FluentButton(p, s, primary: false) { Text = L.Cancel, DialogResult = DialogResult.Cancel };
        var size = new Size(Px(104), Px(34));
        int top = field.Bottom + Px(20);
        cancel.Bounds = new Rectangle(new Point(margin + width - size.Width, top), size);
        ok.Bounds = new Rectangle(new Point(cancel.Left - Px(8) - size.Width, top), size);

        Controls.AddRange([field, ok, cancel]);
        ClientSize = new Size(width + 2 * margin, top + size.Height + margin);
        AcceptButton = ok;
        CancelButton = cancel;
        if (Anim.Enabled)
            Opacity = 0;
        Shown += (_, _) =>
        {
            Anim.Run(140, t => { if (!IsDisposed) Opacity = t; });
            _box.SelectAll();
            _box.Focus();
            Activate();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var p = MenuPalette.Current;
        int dark = p.Light ? 0 : 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); // ciemny pasek tytułu (Windows 10/11)
        int caption = ColorTranslator.ToWin32(p.Background);
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int)); // pasek tytułu w kolorze okna (Windows 11)
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Zaokrąglone pole tekstowe; po wejściu kursora od środka rozwija się linia w kolorze aplikacji.</summary>
    private sealed class FluentField : Panel
    {
        private readonly MenuPalette _p;
        private readonly Color _fill;
        private readonly float _s;
        private readonly TextBox _box;
        private double _line;
        private IDisposable? _anim;

        public FluentField(TextBox box, MenuPalette p, Color fill, float s)
        {
            (_box, _p, _fill, _s) = (box, p, fill, s);
            DoubleBuffered = true;
            ResizeRedraw = true;
            Cursor = Cursors.IBeam;
            Controls.Add(box);
            box.GotFocus += (_, _) => LineTo(1);
            box.LostFocus += (_, _) => LineTo(0);
            MouseDown += (_, _) => box.Focus();
        }

        private void LineTo(double to)
        {
            double from = _line;
            _anim?.Dispose();
            _anim = Anim.Run(180, t => { _line = from + (to - from) * t; if (!IsDisposed) Invalidate(); });
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = (int)(12 * _s);
            _box.SetBounds(pad, (Height - _box.Height) / 2, Width - 2 * pad, _box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = FluentMenu.RoundedPath(r, 6 * _s);
            using (var brush = new SolidBrush(_fill))
                g.FillPath(brush, path);
            using (var pen = new Pen(_p.Border, Math.Max(1, _s)))
                g.DrawPath(pen, path);
            if (_line <= 0)
                return;
            g.SetClip(path, CombineMode.Intersect);
            float w = (float)(Width * _line), h = 2 * _s;
            using var line = new SolidBrush(_p.Accent);
            g.FillRectangle(line, (Width - w) / 2, Height - h, w, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Zaokrąglony przycisk: główny (kolor aplikacji) albo zwykły, z płynnym podświetleniem.</summary>
    private sealed class FluentButton : Button
    {
        private readonly MenuPalette _p;
        private readonly float _s;
        private readonly bool _primary;
        private double _hover;
        private bool _down;
        private IDisposable? _anim;

        public FluentButton(MenuPalette p, float s, bool primary)
        {
            (_p, _s, _primary) = (p, s, primary);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        private void HoverTo(double to)
        {
            double from = _hover;
            _anim?.Dispose();
            _anim = Anim.Run(120, t => { _hover = from + (to - from) * t; if (!IsDisposed) Invalidate(); });
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); HoverTo(1); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); HoverTo(0); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; base.OnMouseUp(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_p.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rest = _primary ? _p.Accent : Anim.Blend(_p.Background, _p.Hover, 0.6);
            var hover = _primary ? Anim.Blend(_p.Accent, Color.White, 0.14) : _p.Hover;
            var fill = Anim.Blend(rest, hover, _hover);
            if (_down)
                fill = Anim.Blend(fill, _p.Background, 0.2);
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using var path = FluentMenu.RoundedPath(r, 6 * _s);
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            if (!_primary)
            {
                using var pen = new Pen(_p.Border, Math.Max(1, _s));
                g.DrawPath(pen, path);
            }
            var ink = _primary ? Theme.InkOn(_p.Accent) : _p.Text;
            if (Focused && ShowFocusCues)
            {
                using var ring = new Pen(ink, 1.5f * _s);
                using var inner = FluentMenu.RoundedPath(RectangleF.Inflate(r, -3 * _s, -3 * _s), 4 * _s);
                g.DrawPath(ring, inner);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim?.Dispose();
            base.Dispose(disposing);
        }
    }
}
