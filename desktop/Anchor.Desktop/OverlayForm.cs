namespace Anchor.Desktop;

/// <summary>
/// Phone-lock overlay: shown only after explicit PC-lock opt-in. TopMost cover with
/// visible reason, countdown, and emergency unlock. Esc / Dismiss / Alt+F4 hide it
/// immediately. Must never be a blank dark plane, must never hide from Alt+Tab, and
/// must failsafe-hide if content cannot be rendered / refreshed within 10s.
/// </summary>
internal sealed class OverlayForm : Form
{
    private readonly Label _reason = new();
    private readonly Label _timeLeft = new();
    private readonly Label _hint = new();
    private readonly Label _status = new();
    private readonly TextBox _code = new();
    private readonly Button _unlockBtn = new();
    private readonly Button _passBtn = new();
    private readonly Button _dismissBtn = new();
    private readonly System.Windows.Forms.Timer _failsafe = new() { Interval = 10_000 };
    private DateTime _shownUtc;
    private bool _contentReady;
    private bool _failsafeFired;

    public event Func<string, Task<bool>>? UnlockWithCodeRequested;
    public event Func<Task<bool>>? EmergencyPassRequested;
    public event Action? FailsafeHideRequested;
    public event Action? DismissRequested;

    public OverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        // Visible in taskbar / Alt+Tab — never WS_EX_TOOLWINDOW.
        ShowInTaskbar = true;
        TopMost = true;
        BackColor = Color.FromArgb(18, 22, 28);
        ForeColor = Color.White;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        ControlBox = false;
        MaximizeBox = false;
        MinimizeBox = false;
        KeyPreview = true;
        Text = "Anchor — Locked";
        // Icon only — do not alter lock/TopMost/failsafe behaviour.
        try { Icon = AppIcon.WinForms; }
        catch { /* ignore */ }

        _reason.AutoSize = false;
        _reason.TextAlign = ContentAlignment.MiddleCenter;
        _reason.Font = new Font("Segoe UI", 28, FontStyle.Bold);
        _reason.ForeColor = Color.White;
        _reason.Text = "Loading lock…";

        _timeLeft.AutoSize = false;
        _timeLeft.TextAlign = ContentAlignment.MiddleCenter;
        _timeLeft.Font = new Font("Segoe UI", 18, FontStyle.Regular);
        _timeLeft.ForeColor = Color.FromArgb(200, 200, 210);
        _timeLeft.Text = "…";

        _hint.AutoSize = false;
        _hint.TextAlign = ContentAlignment.MiddleCenter;
        _hint.Font = new Font("Segoe UI", 12, FontStyle.Regular);
        _hint.ForeColor = Color.FromArgb(160, 170, 185);
        _hint.Text = "Esc or Dismiss returns to Windows immediately. Ctrl+Alt+Shift+Q exits Anchor.";

        _status.AutoSize = false;
        _status.TextAlign = ContentAlignment.MiddleCenter;
        _status.Font = new Font("Segoe UI", 11, FontStyle.Regular);
        _status.ForeColor = Color.FromArgb(220, 180, 120);
        _status.Text = string.Empty;

        _code.Font = new Font("Segoe UI", 14);
        _code.UseSystemPasswordChar = true;
        _code.PlaceholderText = "Emergency unlock code";
        _code.MaxLength = 64;

        _unlockBtn.Text = "Unlock";
        _unlockBtn.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        _unlockBtn.FlatStyle = FlatStyle.Flat;
        _unlockBtn.BackColor = Color.FromArgb(40, 90, 160);
        _unlockBtn.ForeColor = Color.White;
        _unlockBtn.Click += async (_, _) => await TryUnlockWithCodeAsync();

        _passBtn.Text = "Use emergency pass";
        _passBtn.Font = new Font("Segoe UI", 12, FontStyle.Regular);
        _passBtn.FlatStyle = FlatStyle.Flat;
        _passBtn.BackColor = Color.FromArgb(45, 55, 70);
        _passBtn.ForeColor = Color.White;
        _passBtn.Click += async (_, _) => await TryEmergencyPassAsync();

        _dismissBtn.Text = "Dismiss";
        _dismissBtn.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        _dismissBtn.FlatStyle = FlatStyle.Flat;
        _dismissBtn.BackColor = Color.FromArgb(70, 90, 70);
        _dismissBtn.ForeColor = Color.White;
        _dismissBtn.Click += (_, _) => RequestDismiss();

        Controls.Add(_reason);
        Controls.Add(_timeLeft);
        Controls.Add(_hint);
        Controls.Add(_code);
        Controls.Add(_unlockBtn);
        Controls.Add(_passBtn);
        Controls.Add(_dismissBtn);
        Controls.Add(_status);

        Resize += (_, _) => LayoutControls();
        LayoutControls();

        _failsafe.Tick += (_, _) =>
        {
            _failsafe.Stop();
            if (_contentReady && !_failsafeFired) return;
            _failsafeFired = true;
            AppLog.Error("OverlayForm failsafe: content not ready within 10s — hiding");
            FailsafeHideRequested?.Invoke();
            try { Hide(); } catch { /* ignore */ }
        };

        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                RequestDismiss();
                return;
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                await TryUnlockWithCodeAsync();
            }
        };
    }

    /// <summary>Mark a fresh show; starts the 10s render/state failsafe.</summary>
    public void BeginShowCycle()
    {
        _contentReady = false;
        _failsafeFired = false;
        _shownUtc = DateTime.UtcNow;
        _reason.Text = "Loading lock…";
        _timeLeft.Text = "…";
        _status.Text = string.Empty;
        _failsafe.Stop();
        _failsafe.Interval = 10_000;
        _failsafe.Start();
    }

    public void UpdateContent(string reason, int? remainingSeconds)
    {
        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (text == null)
        {
            // No clear reason — do not claim ready; failsafe will hide.
            _contentReady = false;
            _reason.Text = "Lock active (waiting for reason…)";
            return;
        }

        _reason.Text = text;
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

        _contentReady = true;
        _failsafe.Stop();
        LayoutControls();
        Invalidate(true);
        Update();
    }

    public bool ContentReady => _contentReady;

    public TimeSpan ShownFor => DateTime.UtcNow - _shownUtc;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Soft topmost once on show — EvaluateOverlay must not reassert every second.
        try
        {
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
        }
        catch { /* ignore */ }
        _code.Focus();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            _failsafe.Stop();
            _contentReady = false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Alt+F4 / close must dismiss immediately — never trap the PC.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            RequestDismiss();
            return;
        }

        base.OnFormClosing(e);
    }

    private void RequestDismiss()
    {
        try { DismissRequested?.Invoke(); }
        catch (Exception ex) { AppLog.Error("OverlayForm dismiss", ex); }
        try { Hide(); } catch { /* ignore */ }
    }

    private async Task TryUnlockWithCodeAsync()
    {
        var code = _code.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
        {
            _status.Text = "Enter emergency unlock code.";
            return;
        }

        _status.Text = "Unlocking…";
        _unlockBtn.Enabled = false;
        try
        {
            var handler = UnlockWithCodeRequested;
            var ok = handler != null && await handler(code).ConfigureAwait(true);
            // Never log or echo the code value.
            _code.Clear();
            _status.Text = ok ? "Unlocked." : "Unlock failed — check code or try emergency pass.";
        }
        catch (Exception ex)
        {
            AppLog.Error("OverlayForm unlock", ex);
            _status.Text = "Unlock failed.";
        }
        finally
        {
            _unlockBtn.Enabled = true;
        }
    }

    private async Task TryEmergencyPassAsync()
    {
        _status.Text = "Requesting emergency pass…";
        _passBtn.Enabled = false;
        try
        {
            var handler = EmergencyPassRequested;
            var ok = handler != null && await handler().ConfigureAwait(true);
            _status.Text = ok ? "Emergency pass used." : "Emergency pass unavailable.";
        }
        catch (Exception ex)
        {
            AppLog.Error("OverlayForm emergency pass", ex);
            _status.Text = "Emergency pass failed.";
        }
        finally
        {
            _passBtn.Enabled = true;
        }
    }

    private void LayoutControls()
    {
        var w = Math.Max(320, ClientSize.Width);
        var h = Math.Max(400, ClientSize.Height);
        var cx = w / 2;
        _reason.SetBounds(40, h / 2 - 160, w - 80, 80);
        _timeLeft.SetBounds(40, h / 2 - 70, w - 80, 40);
        _hint.SetBounds(40, h / 2 - 20, w - 80, 36);

        var fieldW = Math.Min(420, w - 80);
        _code.SetBounds(cx - fieldW / 2, h / 2 + 30, fieldW - 110, 36);
        _unlockBtn.SetBounds(cx + fieldW / 2 - 100, h / 2 + 30, 100, 36);
        _passBtn.SetBounds(cx - fieldW / 2, h / 2 + 80, fieldW, 40);
        _dismissBtn.SetBounds(cx - fieldW / 2, h / 2 + 128, fieldW, 40);
        _status.SetBounds(40, h / 2 + 176, w - 80, 36);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _failsafe.Stop();
            _failsafe.Dispose();
        }

        base.Dispose(disposing);
    }
}
