namespace POS.Application.DTOs.PhoneLock;

public class PhoneLockConfigDto
{
    public string Id { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool StrictMode { get; set; }
    public string Timezone { get; set; } = "Europe/Athens";
    public List<AllowlistEntryDto> Allowlist { get; set; } = new();
    public ScheduleWindowDto Bedtime { get; set; } = new();
    public ToggleScheduleDto MorningUntilChecklist { get; set; } = new();
    public OnTrackSettingsDto OnTrack { get; set; } = new();
    public List<DailyAppCapDto> DailyCaps { get; set; } = new();
    public string DailyCapResetTime { get; set; } = "04:00";
    public EmergencyEscapeDto Emergency { get; set; } = new();
    public PhysicalKeySettingsDto PhysicalKey { get; set; } = new();
    public CoolingOffSettingsDto CoolingOff { get; set; } = new();
    public EmergencyPassSettingsDto EmergencyPass { get; set; } = new();
    public MissionAlarmSettingsDto MissionAlarm { get; set; } = new();
    public FocusSessionSettingsDto FocusSession { get; set; } = new();
    public FrictionSettingsDto Friction { get; set; } = new();
    public HabitPriceSettingsDto HabitPrice { get; set; } = new();
    public WindDownSettingsDto WindDown { get; set; } = new();
    public ActiveLockDto? ActiveLock { get; set; }
    public ActiveFocusDto? ActiveFocus { get; set; }
    public List<PendingChangeDto> Pending { get; set; } = new();
    public ConsequenceDto? TodayConsequence { get; set; }
    public BannedInstallDto BannedInstall { get; set; } = new();
    public AdultBlockDto AdultBlock { get; set; } = new();
    public PrivateDnsSettingsDto PrivateDns { get; set; } = new();
    public OverrideExitSettingsDto OverrideExit { get; set; } = new();
    public ProblematicAppsDto ProblematicApps { get; set; } = new();
}

public class AllowlistEntryDto
{
    public string PackageName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Builtin { get; set; }
}

public class ScheduleWindowDto
{
    public bool Enabled { get; set; }
    public int StartMinutes { get; set; }
    public int EndMinutes { get; set; }
    public List<int> ActiveDays { get; set; } = new();
}

public class ToggleScheduleDto
{
    public bool Enabled { get; set; }
    public int StartMinutes { get; set; }
    public int EndMinutes { get; set; }
}

public class OnTrackSettingsDto
{
    public bool Enabled { get; set; }
    public int StartMinutes { get; set; }
    public int EndMinutes { get; set; }
    public List<int> ActiveDays { get; set; } = new();
    public int IntervalMinutes { get; set; }
    public int MissThreshold { get; set; }
    public int LockMinutesAfterMiss { get; set; }
    public int MissAfterSeconds { get; set; }
}

public class DailyAppCapDto
{
    public string Id { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int MinutesPerDay { get; set; }
}

public class EmergencyEscapeDto
{
    public int HoldSeconds { get; set; }
    public string Code { get; set; } = string.Empty;
}

public class ActiveLockDto
{
    public bool Active { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool UntilChecklistDone { get; set; }
    public bool ManualOverrideUnlock { get; set; }
    public int? RemainingSeconds { get; set; }
}

public class PhoneLockStatusDto
{
    public bool LockActive { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int? RemainingSeconds { get; set; }
    public bool UntilChecklistDone { get; set; }
    public int ChecklistRemaining { get; set; }
    public List<string> ChecklistTitles { get; set; } = new();
    public bool StrictMode { get; set; }
    public bool Enabled { get; set; }
    public List<string> AllowlistPackages { get; set; } = new();
    public List<string> CapLockedPackages { get; set; } = new();
    public EmergencyEscapeDto Emergency { get; set; } = new();
    public OnTrackSettingsDto OnTrack { get; set; } = new();
    public string LocalDate { get; set; } = string.Empty;
    public string Timezone { get; set; } = "Europe/Athens";
    public PhysicalKeySettingsDto PhysicalKey { get; set; } = new();
    public CoolingOffSettingsDto CoolingOff { get; set; } = new();
    public EmergencyPassSettingsDto EmergencyPass { get; set; } = new();
    public MissionAlarmSettingsDto MissionAlarm { get; set; } = new();
    public FocusSessionSettingsDto FocusSession { get; set; } = new();
    public FrictionSettingsDto Friction { get; set; } = new();
    public HabitPriceSettingsDto HabitPrice { get; set; } = new();
    public WindDownSettingsDto WindDown { get; set; } = new();
    public ActiveFocusDto? ActiveFocus { get; set; }
    public List<PendingChangeDto> Pending { get; set; } = new();
    public ConsequenceDto? TodayConsequence { get; set; }
    public DailyCountersDto? Counters { get; set; }
    public MissionAlarmStatusDto? MissionAlarmStatus { get; set; }
    public bool RequirePhysicalKeyForUnlock { get; set; }
    public WindDownCapabilityDto? WindDownStatus { get; set; }
    public BannedInstallDto BannedInstall { get; set; } = new();
    public AdultBlockDto AdultBlock { get; set; } = new();
    public PrivateDnsSettingsDto PrivateDns { get; set; } = new();
    public OverrideExitSettingsDto OverrideExit { get; set; } = new();
    public ProblematicAppsDto ProblematicApps { get; set; } = new();
    public bool OverridePauseActive { get; set; }
    public DateTime? OverridePauseUntilUtc { get; set; }
}

public class UpdatePhoneLockConfigRequest
{
    public bool? Enabled { get; set; }
    public bool? StrictMode { get; set; }
    public string? Timezone { get; set; }
    public List<AllowlistEntryDto>? Allowlist { get; set; }
    public ScheduleWindowDto? Bedtime { get; set; }
    public ToggleScheduleDto? MorningUntilChecklist { get; set; }
    public OnTrackSettingsDto? OnTrack { get; set; }
    public List<DailyAppCapDto>? DailyCaps { get; set; }
    public string? DailyCapResetTime { get; set; }
    public EmergencyEscapeDto? Emergency { get; set; }
    public PhysicalKeySettingsDto? PhysicalKey { get; set; }
    public CoolingOffSettingsDto? CoolingOff { get; set; }
    public EmergencyPassSettingsDto? EmergencyPass { get; set; }
    public MissionAlarmSettingsDto? MissionAlarm { get; set; }
    public FocusSessionSettingsDto? FocusSession { get; set; }
    public FrictionSettingsDto? Friction { get; set; }
    public HabitPriceSettingsDto? HabitPrice { get; set; }
    public WindDownSettingsDto? WindDown { get; set; }
    public PrivateDnsSettingsDto? PrivateDns { get; set; }
    public OverrideExitSettingsDto? OverrideExit { get; set; }
    public BannedInstallDto? BannedInstall { get; set; }
    public AdultBlockDto? AdultBlock { get; set; }
    /// <summary>Coordinator/API override: skip cooling-off and apply all fields now.</summary>
    public bool OverrideCoolingOff { get; set; }
    /// <summary>Physical key token when loosening while requireForLoosen is on.</summary>
    public string? KeyToken { get; set; }
}

public class ManualLockRequest
{
    public string? Reason { get; set; }
    public int? Minutes { get; set; }
    public string? Source { get; set; }
    public bool UntilChecklistDone { get; set; }
}

public class ManualUnlockRequest
{
    public bool Override { get; set; } = true;
    public string? Code { get; set; }
    public string? Source { get; set; }
    public string? KeyToken { get; set; }
}

public class UpsertAllowlistRequest
{
    public string PackageName { get; set; } = string.Empty;
    public string? Label { get; set; }
}

public class ReplaceAllowlistRequest
{
    public List<AllowlistEntryDto> Packages { get; set; } = new();
}

public class UpsertDailyCapRequest
{
    public string PackageName { get; set; } = string.Empty;
    public string? Label { get; set; }
    public int MinutesPerDay { get; set; }
}

public class OnTrackAnswerRequest
{
    public string Answer { get; set; } = string.Empty;
    public string? PromptId { get; set; }
    public DateTime? ShownAtUtc { get; set; }
    public string? DeviceId { get; set; }
    public string? Platform { get; set; }
}

public class OnTrackCheckInDto
{
    public string Id { get; set; } = string.Empty;
    public string LocalDate { get; set; } = string.Empty;
    public string PromptId { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public DateTime? ShownAtUtc { get; set; }
    public DateTime AnsweredAtUtc { get; set; }
    public bool TriggeredLock { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
}

public class OnTrackScoreDto
{
    public string LocalDate { get; set; } = string.Empty;
    public int YesCount { get; set; }
    public int NoCount { get; set; }
    public int MissCount { get; set; }
    public int Total { get; set; }
    public double ScorePercent { get; set; }
    public int ConsecutiveMisses { get; set; }
}

public class UsagePackageReportDto
{
    public string PackageName { get; set; } = string.Empty;
    public double UsedMinutes { get; set; }
}

/// <summary>Desktop interval usage row (domain or process key + seconds).</summary>
public class UsageItemReportDto
{
    public string Key { get; set; } = string.Empty;
    public string? Category { get; set; }
    public double Seconds { get; set; }
}

public class UsageReportRequest
{
    public string? LocalDate { get; set; }
    public string? DeviceId { get; set; }
    public string? Platform { get; set; }
    /// <summary>Legacy phone cumulative minutes (replace for that device slice).</summary>
    public List<UsagePackageReportDto> Packages { get; set; } = new();
    /// <summary>Desktop delta seconds (added for that device slice).</summary>
    public List<UsageItemReportDto> Items { get; set; } = new();
}

public class UsageVsCapDto
{
    public string LocalDate { get; set; } = string.Empty;
    public string DailyCapResetTime { get; set; } = "04:00";
    public List<UsageCapRowDto> Apps { get; set; } = new();
}

public class UsageCapRowDto
{
    public string CapId { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int MinutesPerDay { get; set; }
    public double UsedMinutes { get; set; }
    public double RemainingMinutes { get; set; }
    public bool CapHit { get; set; }
}
