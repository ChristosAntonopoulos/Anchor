namespace Anchor.Desktop;

/// <summary>Topmost fullscreen lock overlay — no close button; reason + time left.</summary>
internal sealed class OverlayForm : Form
{
    private readonly Label _reason = new();
    private readonly Label _timeLeft = new();
    private System.Windows.Forms.Timer? _tick;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(12, 14, 18);
        ForeColor = Color.White;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        ControlBox = false;
        MaximizeBox = false;
        MinimizeBox = false;

        _reason.AutoSize = false;
        _reason.Dock = DockStyle.None;
        _reason.TextAlign = ContentAlignment.MiddleCenter;
        _reason.Font = new Font("Segoe UI", 28, FontStyle.Bold);
        _reason.ForeColor = Color.White;

        _timeLeft.AutoSize = false;
        _timeLeft.TextAlign = ContentAlignment.MiddleCenter;
        _timeLeft.Font = new Font("Segoe UI", 18, FontStyle.Regular);
        _timeLeft.ForeColor = Color.FromArgb(200, 200, 210);

        Controls.Add(_reason);
        Controls.Add(_timeLeft);
        Resize += (_, _) => LayoutLabels();
        LayoutLabels();

        _tick = new System.Windows.Forms.Timer { Interval = 1000 };
        _tick.Tick += (_, _) =>
        {
            NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
        };
        _tick.Start();
    }

    public void UpdateContent(string reason, int? remainingSeconds)
    {
        _reason.Text = string.IsNullOrWhiteSpace(reason) ? "Locked" : reason;
        if (remainingSeconds is > 0)
        {
            var m = remainingSeconds.Value / 60;
            var s = remainingSeconds.Value % 60;
            _timeLeft.Text = $"Time left: {m:D2}:{s:D2}";
        }
        else if (remainingSeconds == 0)
        {
            _timeLeft.Text = "Time left: 00:00";
        }
        else
        {
            _timeLeft.Text = "Until unlock / checklist";
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW — hide from alt-tab a bit
            return cp;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            return;
        }

        base.OnFormClosing(e);
    }

    private void LayoutLabels()
    {
        var w = ClientSize.Width;
        var h = ClientSize.Height;
        _reason.SetBounds(40, h / 2 - 80, w - 80, 80);
        _timeLeft.SetBounds(40, h / 2 + 10, w - 80, 40);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tick?.Stop();
            _tick?.Dispose();
        }

        base.Dispose(disposing);
    }
}
