using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Icon = System.Drawing.Icon;
using ImageSource = System.Windows.Media.ImageSource;

namespace Anchor.Desktop;

/// <summary>Loads the embedded Anchor application icon for tray / WPF / WinForms surfaces.</summary>
internal static class AppIcon
{
    private static Icon? _winForms;
    private static ImageSource? _wpf;
    private static readonly object Gate = new();

    public static Icon WinForms
    {
        get
        {
            Ensure();
            // Fresh clone per caller — NotifyIcon/Form may dispose Icon independently.
            if (_winForms != null)
                return (Icon)_winForms.Clone();
            return (Icon)SystemIcons.Application.Clone();
        }
    }

    public static ImageSource? Wpf
    {
        get
        {
            Ensure();
            return _wpf;
        }
    }

    private static void Ensure()
    {
        if (_winForms != null) return;
        lock (Gate)
        {
            if (_winForms != null) return;
            try
            {
                using var stream = OpenIconStream();
                if (stream != null)
                {
                    // Clone so the stream can close; keep a large icon for tray crispness.
                    using var loaded = new Icon(stream, 256, 256);
                    _winForms = (Icon)loaded.Clone();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("AppIcon embed", ex);
            }

            if (_winForms == null)
            {
                try
                {
                    var path = Environment.ProcessPath
                        ?? System.Windows.Forms.Application.ExecutablePath;
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        var associated = Icon.ExtractAssociatedIcon(path);
                        if (associated != null)
                            _winForms = associated;
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error("AppIcon ExtractAssociatedIcon", ex);
                }
            }

            if (_winForms != null)
            {
                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(
                        _winForms.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    _wpf = src;
                }
                catch (Exception ex)
                {
                    AppLog.Error("AppIcon Wpf convert", ex);
                }
            }
        }
    }

    private static Stream? OpenIconStream()
    {
        var asm = Assembly.GetExecutingAssembly();
        // Prefer explicit logical name, then any *anchor.ico resource.
        foreach (var name in asm.GetManifestResourceNames())
        {
            if (name.EndsWith("anchor.ico", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("Assets.anchor.ico", StringComparison.OrdinalIgnoreCase))
                return asm.GetManifestResourceStream(name);
        }

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "anchor.ico");
        if (File.Exists(path))
            return File.OpenRead(path);
        return null;
    }
}
