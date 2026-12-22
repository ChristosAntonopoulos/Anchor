namespace POS.Application.DTOs.PhoneLock;

public class DeviceGuardDto
{
    public BannedInstallDto BannedInstall { get; set; } = new();
    public AdultBlockDto AdultBlock { get; set; } = new();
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
