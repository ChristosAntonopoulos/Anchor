using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Anchor.Desktop.Launcher;

internal sealed class IconCache
{
    private static string CacheDir =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop", "cache", "icons");

    private readonly Dictionary<string, ImageSource> _mem = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public ImageSource? TryGetCached(string pinId)
    {
        lock (_gate)
        {
            if (_mem.TryGetValue(pinId, out var img)) return img;
        }

        try
        {
            var path = Path.Combine(CacheDir, $"{Sanitize(pinId)}.png");
            if (!File.Exists(path)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            lock (_gate) _mem[pinId] = bmp;
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public void LoadAsync(string pinId, string? targetPath, Action<ImageSource?> onReady, Dispatcher dispatcher)
    {
        var existing = TryGetCached(pinId);
        if (existing != null)
        {
            onReady(existing);
            return;
        }

        _ = Task.Run(() =>
        {
            ImageSource? src = null;
            try
            {
                src = ExtractIcon(targetPath);
                if (src != null)
                    Persist(pinId, src);
            }
            catch (Exception ex)
            {
                AppLog.Error($"IconCache.LoadAsync {pinId}", ex);
            }

            dispatcher.BeginInvoke(() =>
            {
                if (src != null)
                {
                    lock (_gate) _mem[pinId] = src;
                }
                onReady(src);
            });
        });
    }

    private static ImageSource? ExtractIcon(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
            return null;

        var shinfo = new NativeMethods.SHFILEINFO();
        var h = NativeMethods.SHGetFileInfo(
            path!,
            0,
            ref shinfo,
            (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
            NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_LARGEICON);
        if (h == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero)
            return null;

        try
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(
                shinfo.hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally
        {
            NativeMethods.DestroyIcon(shinfo.hIcon);
        }
    }

    private static void Persist(string pinId, ImageSource src)
    {
        try
        {
            Directory.CreateDirectory(CacheDir);
            var path = Path.Combine(CacheDir, $"{Sanitize(pinId)}.png");
            if (src is not BitmapSource bmp) return;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(path);
            encoder.Save(fs);
        }
        catch (Exception ex)
        {
            AppLog.Error("IconCache.Persist", ex);
        }
    }

    private static string Sanitize(string id)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            id = id.Replace(c, '_');
        return id;
    }
}
