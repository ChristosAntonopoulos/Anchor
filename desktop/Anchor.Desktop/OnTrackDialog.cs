using WinFormsButton = System.Windows.Forms.Button;
using WinFormsColor = System.Drawing.Color;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using WinFormsFlatStyle = System.Windows.Forms.FlatStyle;
using WinFormsForm = System.Windows.Forms.Form;
using WinFormsFormBorderStyle = System.Windows.Forms.FormBorderStyle;
using WinFormsFormStartPosition = System.Windows.Forms.FormStartPosition;
using WinFormsFormWindowState = System.Windows.Forms.FormWindowState;
using WinFormsIWin32Window = System.Windows.Forms.IWin32Window;
using WinFormsLabel = System.Windows.Forms.Label;

namespace Anchor.Desktop;

/// <summary>
/// Small dark Yes/No prompt. Never fullscreen, TopMost, or an overlay. Esc, No, and
/// window close dismiss immediately. No keyboard or mouse hooks. The modal owner
/// must be a hidden non-TopMost form, never the lock overlay.
/// </summary>
internal static class OnTrackDialog
{
    public static string Show(WinFormsIWin32Window owner)
    {
        using var form = new WinFormsForm
        {
            Text = OnTrackDialogTheme.Title,
            Width = OnTrackDialogTheme.Width,
            Height = OnTrackDialogTheme.Height,
            FormBorderStyle = WinFormsFormBorderStyle.FixedDialog,
            StartPosition = WinFormsFormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = true,
            TopMost = OnTrackDialogTheme.AllowTopmost,
            WindowState = WinFormsFormWindowState.Normal,
            BackColor = WinColor(OnTrackDialogTheme.FormRgb),
            ForeColor = WinColor(OnTrackDialogTheme.TextRgb)
        };

        var question = new WinFormsLabel
        {
            Text = OnTrackDialogTheme.Question,
            Left = 16,
            Top = 20,
            Width = 312,
            Height = 28,
            BackColor = WinColor(OnTrackDialogTheme.FormRgb),
            ForeColor = WinColor(OnTrackDialogTheme.TextRgb)
        };

        var yes = CreateDialogButton(OnTrackDialogTheme.YesLabel, 160, WinFormsDialogResult.Yes);
        var no = CreateDialogButton(OnTrackDialogTheme.NoLabel, 252, WinFormsDialogResult.No);
        form.Controls.Add(question);
        form.Controls.Add(yes);
        form.Controls.Add(no);
        form.AcceptButton = yes;
        form.CancelButton = no;
        DesktopTitleBarChrome.Attach(form);

        // Always pass an explicit owner. Parameterless ShowDialog() uses
        // GetActiveWindow(), which can be the TopMost lock overlay.
        var result = form.ShowDialog(owner);

        return OnTrackDialogTheme.AnswerFromDialogResult(result.ToString());
    }

    private static WinFormsButton CreateDialogButton(string text, int left, WinFormsDialogResult result)
    {
        var button = new WinFormsButton
        {
            Text = text,
            Left = left,
            Top = 64,
            Width = 80,
            DialogResult = result,
            FlatStyle = WinFormsFlatStyle.Flat,
            BackColor = WinColor(OnTrackDialogTheme.ButtonRgb),
            ForeColor = WinColor(OnTrackDialogTheme.TextRgb),
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        button.FlatAppearance.BorderColor = WinColor(OnTrackDialogTheme.BorderRgb);
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = WinColor(OnTrackDialogTheme.HoverRgb);
        button.FlatAppearance.MouseDownBackColor = WinColor(OnTrackDialogTheme.PressedRgb);
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = WinColor(OnTrackDialogTheme.FocusRgb);
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = WinColor(OnTrackDialogTheme.BorderRgb);
        return button;
    }

    private static WinFormsColor WinColor((byte R, byte G, byte B) rgb)
        => WinFormsColor.FromArgb(rgb.R, rgb.G, rgb.B);
}
