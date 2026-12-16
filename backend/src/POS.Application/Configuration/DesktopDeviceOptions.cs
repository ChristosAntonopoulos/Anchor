namespace POS.Application.Configuration;

/// <summary>
/// Shared secret for the Windows desktop agent (header X-Device-Key).
/// Optional for phone/CRUD; enforced on /api/desktop/* (except public release GETs)
/// and on phone-lock calls that declare platform=windows.
/// </summary>
public class DesktopDeviceOptions
{
    public const string SectionName = "DesktopDevice";
    public const string HeaderName = "X-Device-Key";
    public const string PlatformHeaderName = "X-Platform";

    /// <summary>Shared secret. Empty disables enforcement (local/dev).</summary>
    public string? Key { get; set; }

    /// <summary>
    /// When true and Key is set, require X-Device-Key on desktop routes and
    /// windows-platform phone-lock traffic. Default true.
    /// </summary>
    public bool RequireKey { get; set; } = true;
}
