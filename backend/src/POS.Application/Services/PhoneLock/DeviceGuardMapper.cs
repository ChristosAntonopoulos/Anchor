using POS.Application.DTOs.PhoneLock;
using POS.Core.Entities.PhoneLock;

namespace POS.Application.Services.PhoneLock;

public static class DeviceGuardMapper
{
    public static BannedInstallSettings DefaultBannedInstall() => new()
    {
        Enabled = true,
        AutoRemove = true,
        Packages = DeviceGuardDefaults.DefaultBannedPackages()
    };

    public static AdultBlockSettings DefaultAdultBlock() => new()
    {
        Enabled = true,
        Domains = DeviceGuardDefaults.DefaultAdultDomains(),
        Keywords = DeviceGuardDefaults.DefaultAdultKeywords(),
        BrowserPackages = DeviceGuardDefaults.DefaultBrowserPackages()
    };

    public static BannedInstallDto MapBanned(BannedInstallSettings? settings)
    {
        settings ??= DefaultBannedInstall();
        return new BannedInstallDto
        {
            Enabled = settings.Enabled,
            AutoRemove = settings.AutoRemove,
            Packages = (settings.Packages ?? new()).Select(MapPackage).ToList()
        };
    }

    public static AdultBlockDto MapAdult(AdultBlockSettings? settings)
    {
        settings ??= DefaultAdultBlock();
        return new AdultBlockDto
        {
            Enabled = settings.Enabled,
            Domains = NormalizeList(settings.Domains),
            Keywords = NormalizeList(settings.Keywords),
            BrowserPackages = NormalizeList(settings.BrowserPackages)
        };
    }

    public static BannedInstallPackageDto MapPackage(BannedInstallPackage p) => new()
    {
        PackageName = p.PackageName,
        Label = p.Label,
        Aliases = p.Aliases ?? new(),
        PlaySearchTerms = p.PlaySearchTerms ?? new(),
        Enabled = p.Enabled,
        Builtin = p.Builtin
    };

    public static List<string> NormalizeList(IEnumerable<string>? values) =>
        (values ?? Array.Empty<string>())
            .Select(v => (v ?? string.Empty).Trim().ToLowerInvariant())
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string NormalizePackage(string? packageName) =>
        (packageName ?? string.Empty).Trim().ToLowerInvariant();

    public static string NormalizeDomain(string? domain)
    {
        var raw = (domain ?? string.Empty).Trim().ToLowerInvariant();
        if (raw.StartsWith("http://")) raw = raw[7..];
        if (raw.StartsWith("https://")) raw = raw[8..];
        raw = raw.Split('/')[0].Split('?')[0];
        if (raw.StartsWith("www.")) raw = raw[4..];
        return raw.Trim('.');
    }
}
