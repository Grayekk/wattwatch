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
        Text = L.RenameTitle;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        BackColor = p.Background;
        ForeColor = p.Text;
        Font = new Font(FluentMenu.UiFamily, 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size((int)(380 * s), (int)(150 * s));
        Padding = new Padding((int)(16 * s));

        var hint = new Label
        {
            Text = L.RenameHint(original),
            ForeColor = p.Secondary,
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = (int)(40 * s),
        };
        _box = new TextBox
        {
            Text = current,
            Dock = DockStyle.Top,
            BackColor = p.Light ? Color.White : Color.FromArgb(0x1F, 0x1F, 0x1F),
            ForeColor = p.Text,
            BorderStyle = BorderStyle.FixedSingle,
            MaxLength = 60,
        };
        var ok = new Button { Text = L.Ok, DialogResult = DialogResult.OK, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = p.Accent, ForeColor = p.Light ? Color.White : Color.FromArgb(0x1A, 0x1A, 0x1A) };
        var cancel = new Button { Text = L.Cancel, DialogResult = DialogResult.Cancel, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = p.Text };
        ok.FlatAppearance.BorderSize = 0;
        cancel.FlatAppearance.BorderColor = p.Border;
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, (int)(10 * s), 0, 0),
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        Controls.Add(buttons);
        Controls.Add(_box);
        Controls.Add(hint);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            _box.SelectAll();
            _box.Focus();
            Activate();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = MenuPalette.Current.Light ? 0 : 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); // ciemny pasek tytułu (Windows 10/11)
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
