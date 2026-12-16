namespace POS.Application.DTOs.PhoneLock;

public class PhysicalKeySettingsDto
{
    public bool Enabled { get; set; }
    public bool RequireForUnlock { get; set; } = true;
    public bool RequireForLoosen { get; set; } = true;
    public bool AllowEmergencyEscape { get; set; } = true;
}

public class CoolingOffSettingsDto
{
    public bool Enabled { get; set; }
    public int Days { get; set; } = 7;
}

public class EmergencyPassSettingsDto
{
    public bool Enabled { get; set; }
    public int Minutes { get; set; } = 15;
    public int PerWeek { get; set; } = 1;
}

public class MissionAlarmSettingsDto
{
    public bool Enabled { get; set; }
    public int AlarmMinutes { get; set; } = 7 * 60 + 15;
    public int ReRingMinutes { get; set; } = 5;
    public int SoundSeconds { get; set; } = 8;
}

public class FocusSessionSettingsDto
{
    public bool Enabled { get; set; }
    public int DefaultMinutes { get; set; } = 30;
}

public class FrictionSettingsDto
{
    public bool Enabled { get; set; }
    public int BaseWaitSeconds { get; set; } = 5;
    public int IncrementSeconds { get; set; } = 5;
    public int MaxWaitSeconds { get; set; } = 60;
    public List<string> FrictionPackages { get; set; } = new();
    public int DailyDeviceUnlockCap { get; set; } = 40;
    public int DailyAppOpenCap { get; set; } = 12;
    public bool EnforceCaps { get; set; } = true;
}

public class HabitPriceSettingsDto
{
    public bool Enabled { get; set; }
    public int BedtimeEarlierMinutes { get; set; } = 30;
    public int CapsPercentReduction { get; set; } = 20;
    public int EodMinutes { get; set; } = 23 * 60;
}

public class WindDownSettingsDto
{
    public bool Enabled { get; set; }
    public int StartMinutes { get; set; } = 23 * 60 + 30;
    public int EndMinutes { get; set; } = 7 * 60 + 15;
    public bool Dnd { get; set; } = true;
    public bool Dim { get; set; } = true;
    public bool Greyscale { get; set; } = true;
    public float DimBrightness { get; set; } = 0.15f;
}

public class ActiveFocusDto
{
    public string SessionId { get; set; } = string.Empty;
    public bool Active { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int Minutes { get; set; }
    public int? RemainingSeconds { get; set; }
}

public class PhoneLockKeyDto
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = "qr";
    public string Label { get; set; } = string.Empty;
    public string TokenHint { get; set; } = string.Empty;
    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RotatedAtUtc { get; set; }
}

public class RegisterPhoneLockKeyRequest
{
    public string Kind { get; set; } = "qr"; // nfc | qr
    public string? Label { get; set; }
    /// <summary>NFC UID or existing QR token. Omit for QR to auto-mint.</summary>
    public string? Token { get; set; }
}

public class PrintableQrDto
{
    public string KeyId { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public string QrImageUrl { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public class UnlockWithKeyRequest
{
    public string Token { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? Purpose { get; set; } // unlock | loosen | mission_ack | register_probe
}

public class PendingChangeDto
{
    public string Id { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string PatchJson { get; set; } = "{}";
    public DateTime QueuedAtUtc { get; set; }
    public DateTime AppliesAtUtc { get; set; }
    public int? CountdownSeconds { get; set; }
    public string Status { get; set; } = "pending";
}

public class ConfigUpdateResultDto
{
    public PhoneLockConfigDto Config { get; set; } = new();
    public List<PendingChangeDto> Pending { get; set; } = new();
    public List<string> AppliedImmediately { get; set; } = new();
    public List<string> QueuedLoosen { get; set; } = new();
    public bool RequiresPhysicalKey { get; set; }
}

public class EmergencyPassStatusDto
{
    public bool Enabled { get; set; }
    public string WeekKey { get; set; } = string.Empty;
    public int UsedCount { get; set; }
    public int PerWeek { get; set; }
    public int Minutes { get; set; }
    public bool Available { get; set; }
    public List<EmergencyPassLogDto> Log { get; set; } = new();
}

public class EmergencyPassLogDto
{
    public string Id { get; set; } = string.Empty;
    public string WeekKey { get; set; } = string.Empty;
    public DateTime UsedAtUtc { get; set; }
    public int Minutes { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public class UseEmergencyPassRequest
{
    public string? Note { get; set; }
    public string? Source { get; set; }
    public bool Override { get; set; }
}

public class StartFocusRequest
{
    public int? Minutes { get; set; }
}

public class EndFocusRequest
{
    public string? FinishedNote { get; set; }
}

public class FailFocusRequest
{
    public string? PackageName { get; set; }
}

public class FrictionOpenRequest
{
    public string PackageName { get; set; } = string.Empty;
}

public class FrictionOpenResultDto
{
    public string PackageName { get; set; } = string.Empty;
    public int OpenCount { get; set; }
    public int WaitSeconds { get; set; }
    public bool CapHit { get; set; }
    public bool DeviceUnlockCapHit { get; set; }
    public string Prompt { get; set; } = "Is this important?";
}

public class RecordDeviceUnlockRequest
{
    public string? Source { get; set; }
}

public class DailyCountersDto
{
    public string LocalDate { get; set; } = string.Empty;
    public int DeviceUnlocks { get; set; }
    public int DeviceUnlockCap { get; set; }
    public Dictionary<string, int> AppOpens { get; set; } = new();
    public int AppOpenCap { get; set; }
    public bool LockTriggered { get; set; }
}

public class ConsequenceDto
{
    public string LocalDate { get; set; } = string.Empty;
    public string SourceDate { get; set; } = string.Empty;
    public List<string> MissedHabits { get; set; } = new();
    public List<string> MissedChecklist { get; set; } = new();
    public int BedtimeEarlierMinutes { get; set; }
    public int CapsPercentReduction { get; set; }
    public string Summary { get; set; } = string.Empty;
    public bool Active { get; set; }
}

public class WindDownCapabilityDto
{
    public bool InWindow { get; set; }
    public bool Enabled { get; set; }
    public bool DndAvailable { get; set; }
    public bool DimAvailable { get; set; }
    public bool GreyscaleAvailable { get; set; }
    public List<string> Missing { get; set; } = new();
    public WindDownSettingsDto Settings { get; set; } = new();
}

public class ReportWindDownCapabilityRequest
{
    public bool DndAvailable { get; set; }
    public bool DimAvailable { get; set; }
    public bool GreyscaleAvailable { get; set; }
    public List<string>? Missing { get; set; }
}

public class MissionAlarmAckRequest
{
    public string Token { get; set; } = string.Empty;
    public string? Source { get; set; }
}

public class MissionAlarmStatusDto
{
    public bool Enabled { get; set; }
    public int AlarmMinutes { get; set; }
    public bool AckedToday { get; set; }
    public bool Ringing { get; set; }
    public string LocalDate { get; set; } = string.Empty;
    public int ReRingMinutes { get; set; }
    public int SoundSeconds { get; set; }
}

public class ApplyPendingOverrideRequest
{
    public bool Override { get; set; } = true;
    public string? KeyToken { get; set; }
}
