namespace Anchor.Desktop.Core;

/// <summary>
/// Converts Win32 monitor pixels from GetMonitorInfo into WPF device-independent
/// pixels. Scale is DpiScale (dpi / 96): 100% = 1.0, 150% = 1.5.
/// </summary>
internal static class MonitorDip
{
    public const double DefaultScale = 1.0;
    public const double MinWidthDip = 320;
    public const double MinHeightDip = 240;
    public const int HomeRowsHint = 6;
    public const double HomeRowReserveDip = 100;
    public const double HomeRowAvailableFloorDip = 200;

    public static double NormalizeScale(double scale) =>
        scale > 0 && !double.IsNaN(scale) && !double.IsInfinity(scale) ? scale : DefaultScale;

    public static double PixelsToDip(double pixels, double scale) =>
        pixels / NormalizeScale(scale);

    public readonly record struct DipRect(double Left, double Top, double Width, double Height);

    /// <summary>
    /// Work-area origin and size in WPF DIPs. Negative or non-zero origins stay signed.
    /// </summary>
    public static DipRect WorkAreaToDip(
        int workX, int workY, int workW, int workH,
        double scaleX, double scaleY)
    {
        var sx = NormalizeScale(scaleX);
        var sy = NormalizeScale(scaleY);
        return new DipRect(
            PixelsToDip(workX, sx),
            PixelsToDip(workY, sy),
            Math.Max(MinWidthDip, PixelsToDip(workW, sx)),
            Math.Max(MinHeightDip, PixelsToDip(workH, sy)));
    }

    /// <summary>
    /// Home grid row height from work-area height in DIPs, matching the prior
    /// clamp of 40–160 after reserving space for the pin dock.
    /// </summary>
    public static double ResponsiveRowHeight(int workHPixels, double scaleY, int rowsHint = HomeRowsHint)
    {
        var workHDip = PixelsToDip(workHPixels, scaleY);
        var available = Math.Max(HomeRowAvailableFloorDip, workHDip - HomeRowReserveDip);
        return Math.Clamp(available / Math.Max(1, rowsHint), 40, 160);
    }
}
