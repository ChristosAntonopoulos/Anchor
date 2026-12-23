namespace POS.Application.DTOs.PhoneLock;

public class DeviceGuardDto
{
    public BannedInstallDto BannedInstall { get; set; } = new();
    public AdultBlockDto AdultBlock { get; set; } = new();
    public PrivateDnsSettingsDto PrivateDns { get; set; } = new();
    public OverrideExitSettingsDto OverrideExit { get; set; } = new();
    public ProblematicAppsDto ProblematicApps { get; set; } = new();
}

public class ProblematicAppsDto
{
    public bool Enabled { get; set; } = true;
    public List<ProblematicAppPackageDto> Packages { get; set; } = new();
}

public class ProblematicAppPackageDto
{
    public string PackageName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public List<string> Aliases { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public bool Builtin { get; set; }
}

public class UpdateProblematicAppsRequest
{
    public bool? Enabled { get; set; }
    public List<ProblematicAppPackageDto>? Packages { get; set; }
}

public class UpsertProblematicAppRequest
{
    public string PackageName { get; set; } = string.Empty;
    public string? Label { get; set; }
    public List<string>? Aliases { get; set; }
    public bool? Enabled { get; set; }
}

public class PrivateDnsSettingsDto
{
    public bool Enabled { get; set; } = true;
    public string Hostname { get; set; } = "family-filter-dns.cleanbrowsing.org";
    public string Provider { get; set; } = "cleanbrowsing";
}

public class OverrideExitSettingsDto
{
    public bool Enabled { get; set; } = true;
    public int ChordHoldMs { get; set; } = 5000;
    public int HiddenHoldMs { get; set; } = 10000;
    public int CountdownSeconds { get; set; } = 60;
    public string PausePhrase { get; set; } = "I need a 15 minute pause";
    public string ReleasePhrase { get; set; } = "I permanently release this phone lock";
    public int TempPauseMinutes { get; set; } = 15;
    public int MaxPausesPerDay { get; set; } = 1;
    public int PermanentCoolingHours { get; set; } = 24;
}

public class UpdatePrivateDnsRequest
{
    public bool? Enabled { get; set; }
    public string? Hostname { get; set; }
    public string? Provider { get; set; }
}

public class UpdateOverrideExitRequest
{
    public bool? Enabled { get; set; }
    public int? ChordHoldMs { get; set; }
    public int? HiddenHoldMs { get; set; }
    public int? CountdownSeconds { get; set; }
    public string? PausePhrase { get; set; }
    public string? ReleasePhrase { get; set; }
    public int? TempPauseMinutes { get; set; }
    public int? MaxPausesPerDay { get; set; }
    public int? PermanentCoolingHours { get; set; }
}

public class PhoneLockOverrideRequest
{
    /// <summary>pause | permanent_request | permanent_apply | permanent_cancel</summary>
    public string Kind { get; set; } = "pause";
    public string? Phrase { get; set; }
    public string? Source { get; set; }
    public string? Note { get; set; }
}

public class PhoneLockOverrideDto
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string LocalDate { get; set; } = string.Empty;
    public bool PhraseMatched { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime AtUtc { get; set; }
    public DateTime? AppliesAtUtc { get; set; }
    public DateTime? PauseUntilUtc { get; set; }
}

public class PhoneLockOverrideStatusDto
{
    public bool PauseActive { get; set; }
    public DateTime? PauseUntilUtc { get; set; }
    public int PausesUsedToday { get; set; }
    public int MaxPausesPerDay { get; set; } = 1;
    public bool PermanentPending { get; set; }
    public DateTime? PermanentAppliesAtUtc { get; set; }
    public OverrideExitSettingsDto Settings { get; set; } = new();
}

public class BannedInstallDto
{
    public bool Enabled { get; set; } = true;
    public bool AutoRemove { get; set; } = true;
    public List<BannedInstallPackageDto> Packages { get; set; } = new();
}

public class BannedInstallPackageDto
{
    public string PackageName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public List<string> Aliases { get; set; } = new();
    public List<string> PlaySearchTerms { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public bool Builtin { get; set; }
}

public class AdultBlockDto
{
    public bool Enabled { get; set; } = true;
    public List<string> Domains { get; set; } = new();
    public List<string> Keywords { get; set; } = new();
    public List<string> BrowserPackages { get; set; } = new();
}

public class UpdateBannedInstallRequest
{
    public bool? Enabled { get; set; }
    public bool? AutoRemove { get; set; }
    public List<BannedInstallPackageDto>? Packages { get; set; }
}

public class UpsertBannedPackageRequest
{
    public string PackageName { get; set; } = string.Empty;
    public string? Label { get; set; }
    public List<string>? Aliases { get; set; }
    public List<string>? PlaySearchTerms { get; set; }
    public bool? Enabled { get; set; }
}

public class UpdateAdultBlockRequest
{
    public bool? Enabled { get; set; }
    public List<string>? Domains { get; set; }
    public List<string>? Keywords { get; set; }
    public List<string>? BrowserPackages { get; set; }
}

public class AdultBlockEntryRequest
{
    public string Value { get; set; } = string.Empty;
}
