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

    public static PrivateDnsSettings DefaultPrivateDns() => new()
    {
        Enabled = true,
        Hostname = DeviceGuardDefaults.DefaultPrivateDnsHostname,
        Provider = "cleanbrowsing"
    };

    public static OverrideExitSettings DefaultOverrideExit() => new();

    public static ProblematicAppsSettings DefaultProblematicApps() => new()
    {
        Enabled = true,
        Packages = DeviceGuardDefaults.DefaultProblematicApps()
    };

    public static PrivateDnsSettingsDto MapPrivateDns(PrivateDnsSettings? settings)
    {
        settings ??= DefaultPrivateDns();
        var host = string.IsNullOrWhiteSpace(settings.Hostname)
            ? DeviceGuardDefaults.DefaultPrivateDnsHostname
            : settings.Hostname.Trim().ToLowerInvariant();
        return new PrivateDnsSettingsDto
        {
            Enabled = settings.Enabled,
            Hostname = host,
            Provider = string.IsNullOrWhiteSpace(settings.Provider) ? "custom" : settings.Provider.Trim().ToLowerInvariant()
        };
    }

    public static OverrideExitSettingsDto MapOverrideExit(OverrideExitSettings? settings)
    {
        settings ??= DefaultOverrideExit();
        return new OverrideExitSettingsDto
        {
            Enabled = settings.Enabled,
            ChordHoldMs = settings.ChordHoldMs,
            HiddenHoldMs = settings.HiddenHoldMs,
            CountdownSeconds = settings.CountdownSeconds,
            PausePhrase = string.IsNullOrWhiteSpace(settings.PausePhrase)
                ? DeviceGuardDefaults.DefaultPausePhrase
                : settings.PausePhrase,
            ReleasePhrase = string.IsNullOrWhiteSpace(settings.ReleasePhrase)
                ? DeviceGuardDefaults.DefaultReleasePhrase
                : settings.ReleasePhrase,
            TempPauseMinutes = settings.TempPauseMinutes,
            MaxPausesPerDay = settings.MaxPausesPerDay,
            PermanentCoolingHours = settings.PermanentCoolingHours
        };
    }

    public static PrivateDnsSettings FromPrivateDnsDto(PrivateDnsSettingsDto dto) => new()
    {
        Enabled = dto.Enabled,
        Hostname = string.IsNullOrWhiteSpace(dto.Hostname)
            ? DeviceGuardDefaults.DefaultPrivateDnsHostname
            : dto.Hostname.Trim().ToLowerInvariant(),
        Provider = string.IsNullOrWhiteSpace(dto.Provider) ? "custom" : dto.Provider.Trim().ToLowerInvariant()
    };

    public static OverrideExitSettings FromOverrideExitDto(OverrideExitSettingsDto dto) => new()
    {
        Enabled = dto.Enabled,
        ChordHoldMs = Math.Clamp(dto.ChordHoldMs, 3000, 15000),
        HiddenHoldMs = Math.Clamp(dto.HiddenHoldMs, 5000, 20000),
        CountdownSeconds = Math.Clamp(dto.CountdownSeconds, 15, 180),
        PausePhrase = string.IsNullOrWhiteSpace(dto.PausePhrase)
            ? DeviceGuardDefaults.DefaultPausePhrase
            : dto.PausePhrase.Trim(),
        ReleasePhrase = string.IsNullOrWhiteSpace(dto.ReleasePhrase)
            ? DeviceGuardDefaults.DefaultReleasePhrase
            : dto.ReleasePhrase.Trim(),
        TempPauseMinutes = Math.Clamp(dto.TempPauseMinutes, 1, 15),
        MaxPausesPerDay = Math.Clamp(dto.MaxPausesPerDay, 1, 3),
        PermanentCoolingHours = Math.Clamp(dto.PermanentCoolingHours, 1, 72)
    };

    public static bool IsBannedCapPackage(string? packageName, BannedInstallSettings? banned)
    {
        var pkg = NormalizePackage(packageName);
        if (pkg.Length == 0) return false;
        banned ??= DefaultBannedInstall();
        foreach (var rule in banned.Packages ?? new())
        {
            if (!rule.Enabled) continue;
            if (string.Equals(NormalizePackage(rule.PackageName), pkg, StringComparison.OrdinalIgnoreCase))
                return true;
            if ((rule.Aliases ?? new()).Any(a => string.Equals(NormalizePackage(a), pkg, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return pkg is "com.whatsapp" or "com.whatsapp.w4b";
    }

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

    public static ProblematicAppsDto MapProblematic(ProblematicAppsSettings? settings)
    {
        settings ??= DefaultProblematicApps();
        return new ProblematicAppsDto
        {
            Enabled = settings.Enabled,
            Packages = (settings.Packages ?? new()).Select(MapProblematicPackage).ToList()
        };
    }

    public static ProblematicAppPackageDto MapProblematicPackage(ProblematicAppPackage p) => new()
    {
        PackageName = p.PackageName,
        Label = p.Label,
        Aliases = p.Aliases ?? new(),
        Enabled = p.Enabled,
        Builtin = p.Builtin
    };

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
