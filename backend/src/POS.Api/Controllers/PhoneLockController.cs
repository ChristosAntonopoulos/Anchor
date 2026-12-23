using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.PhoneLock;
using POS.Application.Services.PhoneLock;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/phone-lock")]
[Tags("PhoneLock")]
public class PhoneLockController : BaseController
{
    private readonly PhoneLockService _service;

    public PhoneLockController(PhoneLockService service)
    {
        _service = service;
    }

    [HttpGet("config")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockConfigDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConfig(CancellationToken ct)
        => Success(await _service.GetConfigAsync(GetUserId(), ct));

    [HttpPut("config")]
    [ProducesResponseType(typeof(ApiResponse<ConfigUpdateResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateConfig([FromBody] UpdatePhoneLockConfigRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpdateConfigAsync(GetUserId(), request, ct), "Phone lock config saved");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
        => Success(await _service.GetStatusAsync(GetUserId(), ct));

    [HttpPost("lock")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Lock([FromBody] ManualLockRequest? request, CancellationToken ct)
        => Success(await _service.ManualLockAsync(GetUserId(), request ?? new ManualLockRequest(), ct), "Locked");

    [HttpPost("unlock")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Unlock([FromBody] ManualUnlockRequest? request, CancellationToken ct)
    {
        try
        {
            var body = request ?? new ManualUnlockRequest { Override = true };
            return Success(await _service.ManualUnlockAsync(GetUserId(), body, ct), "Unlocked");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllowlist(CancellationToken ct)
        => Success(await _service.GetAllowlistAsync(GetUserId(), ct));

    [HttpPut("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReplaceAllowlist([FromBody] ReplaceAllowlistRequest request, CancellationToken ct)
        => Success(await _service.ReplaceAllowlistAsync(GetUserId(), request, ct), "Allowlist replaced");

    [HttpPost("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertAllowlist([FromBody] UpsertAllowlistRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertAllowlistAsync(GetUserId(), request, ct), "Allowlist updated");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("allowlist/{packageName}")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAllowlist(string packageName, CancellationToken ct)
        => Success(await _service.RemoveAllowlistAsync(GetUserId(), packageName, ct), "Allowlist entry removed");

    [HttpGet("caps")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCaps(CancellationToken ct)
        => Success(await _service.GetCapsAsync(GetUserId(), ct));

    [HttpPost("caps")]
    [ProducesResponseType(typeof(ApiResponse<DailyAppCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertCap([FromBody] UpsertDailyCapRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertCapAsync(GetUserId(), request, ct), "Cap saved");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("caps/{id}")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateCap(string id, [FromBody] UpsertDailyCapRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpdateCapAsync(GetUserId(), id, request, ct), "Cap updated");
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Cap not found");
        }
    }

    [HttpDelete("caps/{id}")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteCap(string id, CancellationToken ct)
        => Success(await _service.DeleteCapAsync(GetUserId(), id, ct), "Cap deleted");

    [HttpPost("on-track")]
    [ProducesResponseType(typeof(ApiResponse<OnTrackCheckInDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordOnTrack([FromBody] OnTrackAnswerRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.RecordOnTrackAsync(GetUserId(), request, ct), "Check-in recorded");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("on-track/log")]
    [ProducesResponseType(typeof(ApiResponse<List<OnTrackCheckInDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> OnTrackLog([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetOnTrackLogAsync(GetUserId(), date, ct));

    [HttpGet("on-track/score")]
    [ProducesResponseType(typeof(ApiResponse<OnTrackScoreDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> OnTrackScore([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetOnTrackScoreAsync(GetUserId(), date, ct));

    [HttpPost("usage/report")]
    [ProducesResponseType(typeof(ApiResponse<UsageVsCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportUsage([FromBody] UsageReportRequest request, CancellationToken ct)
        => Success(await _service.ReportUsageAsync(GetUserId(), request, ct), "Usage reported");

    [HttpGet("usage")]
    [ProducesResponseType(typeof(ApiResponse<UsageVsCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsage([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetUsageAsync(GetUserId(), date, ct));

    // ——— Wave 2 ———

    [HttpGet("keys")]
    [ProducesResponseType(typeof(ApiResponse<List<PhoneLockKeyDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListKeys(CancellationToken ct)
        => Success(await _service.Wave2.ListKeysAsync(GetUserId(), ct));

    [HttpPost("keys")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockKeyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RegisterKey([FromBody] RegisterPhoneLockKeyRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.Wave2.RegisterKeyAsync(GetUserId(), request, ct), "Key registered");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("keys/{id}/rotate")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockKeyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RotateKey(string id, CancellationToken ct)
    {
        try
        {
            return Success(await _service.Wave2.RotateKeyAsync(GetUserId(), id, ct), "Key rotated");
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Key not found");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("keys/{id}")]
    [ProducesResponseType(typeof(ApiResponse<List<PhoneLockKeyDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteKey(string id, CancellationToken ct)
        => Success(await _service.Wave2.DeleteKeyAsync(GetUserId(), id, ct), "Key removed");

    [HttpGet("keys/printable-qr")]
    [ProducesResponseType(typeof(ApiResponse<PrintableQrDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PrintableQr([FromQuery] string? keyId, CancellationToken ct)
        => Success(await _service.Wave2.GetPrintableQrAsync(GetUserId(), keyId, ct));

    [HttpPost("unlock-with-key")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UnlockWithKey([FromBody] UnlockWithKeyRequest request, CancellationToken ct)
    {
        try
        {
            var status = await _service.Wave2.UnlockWithKeyAsync(
                GetUserId(),
                request,
                (uid, body, token) => _service.ManualUnlockAsync(uid, body, token),
                ct);
            if (status == null)
                return Success(await _service.GetStatusAsync(GetUserId(), ct), "Mission alarm acknowledged");
            return Success(status, "Unlocked with key");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("pending")]
    [ProducesResponseType(typeof(ApiResponse<List<PendingChangeDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPending(CancellationToken ct)
        => Success(await _service.Wave2.ListPendingAsync(GetUserId(), ct));

    [HttpPost("pending/{id}/cancel")]
    [ProducesResponseType(typeof(ApiResponse<List<PendingChangeDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelPending(string id, CancellationToken ct)
    {
        try
        {
            return Success(await _service.Wave2.CancelPendingAsync(GetUserId(), id, ct), "Pending loosen cancelled");
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Pending change not found");
        }
    }

    [HttpPost("pending/{id}/apply-now")]
    [ProducesResponseType(typeof(ApiResponse<List<PendingChangeDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApplyPendingNow(string id, [FromBody] ApplyPendingOverrideRequest? request, CancellationToken ct)
    {
        try
        {
            var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            return Success(
                await _service.Wave2.ApplyPendingNowAsync(
                    GetUserId(),
                    id,
                    request ?? new ApplyPendingOverrideRequest { Override = true },
                    entity,
                    ct),
                "Pending applied");
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Pending change not found");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("emergency-pass")]
    [ProducesResponseType(typeof(ApiResponse<EmergencyPassStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> EmergencyPassStatus(CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.GetEmergencyPassStatusAsync(GetUserId(), entity, ct));
    }

    [HttpPost("emergency-pass")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UseEmergencyPass([FromBody] UseEmergencyPassRequest? request, CancellationToken ct)
    {
        try
        {
            var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            return Success(
                await _service.Wave2.UseEmergencyPassAsync(
                    GetUserId(),
                    request ?? new UseEmergencyPassRequest(),
                    entity,
                    (uid, body, token) => _service.ManualUnlockAsync(uid, body, token),
                    (uid, body, token) => _service.ManualLockAsync(uid, body, token),
                    ct),
                "Emergency pass used");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("focus/start")]
    [ProducesResponseType(typeof(ApiResponse<ActiveFocusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartFocus([FromBody] StartFocusRequest? request, CancellationToken ct)
    {
        try
        {
            var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            return Success(
                await _service.Wave2.StartFocusAsync(GetUserId(), request ?? new StartFocusRequest(), entity, ct),
                "Focus started");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("focus/end")]
    [ProducesResponseType(typeof(ApiResponse<ActiveFocusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> EndFocus([FromBody] EndFocusRequest? request, CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.EndFocusAsync(GetUserId(), request ?? new EndFocusRequest(), entity, ct), "Focus ended");
    }

    [HttpPost("focus/fail")]
    [ProducesResponseType(typeof(ApiResponse<ActiveFocusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> FailFocus([FromBody] FailFocusRequest? request, CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.FailFocusAsync(GetUserId(), request ?? new FailFocusRequest(), entity, ct), "Focus failed");
    }

    [HttpPost("friction/open")]
    [ProducesResponseType(typeof(ApiResponse<FrictionOpenResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> FrictionOpen([FromBody] FrictionOpenRequest request, CancellationToken ct)
    {
        try
        {
            var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            return Success(await _service.Wave2.RecordFrictionOpenAsync(GetUserId(), request, entity, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("counters/unlock")]
    [ProducesResponseType(typeof(ApiResponse<DailyCountersDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordUnlock([FromBody] RecordDeviceUnlockRequest? request, CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.RecordDeviceUnlockAsync(GetUserId(), request ?? new RecordDeviceUnlockRequest(), entity, ct));
    }

    [HttpGet("counters")]
    [ProducesResponseType(typeof(ApiResponse<DailyCountersDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCounters(CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.GetCountersAsync(GetUserId(), entity, ct));
    }

    [HttpGet("consequences")]
    [ProducesResponseType(typeof(ApiResponse<ConsequenceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConsequence(CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.GetTodayConsequenceAsync(GetUserId(), entity, ct));
    }

    [HttpGet("mission-alarm")]
    [ProducesResponseType(typeof(ApiResponse<MissionAlarmStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MissionAlarmStatus(CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        return Success(await _service.Wave2.GetMissionAlarmStatusAsync(GetUserId(), entity, ct));
    }

    [HttpPost("mission-alarm/ack")]
    [ProducesResponseType(typeof(ApiResponse<MissionAlarmStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MissionAlarmAck([FromBody] MissionAlarmAckRequest request, CancellationToken ct)
    {
        try
        {
            var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            await _service.Wave2.AckMissionAlarmAsync(GetUserId(), request, entity, ct);
            entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
            return Success(await _service.Wave2.GetMissionAlarmStatusAsync(GetUserId(), entity, ct), "Alarm stopped");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("mission-alarm/ringing")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MissionAlarmRinging([FromBody] Dictionary<string, bool> body, CancellationToken ct)
    {
        var ringing = body.TryGetValue("ringing", out var v) && v;
        await _service.Wave2.SetMissionAlarmRingingAsync(GetUserId(), ringing, ct);
        return Success(new { ringing }, "Ringing state updated");
    }

    [HttpPost("wind-down/capability")]
    [ProducesResponseType(typeof(ApiResponse<WindDownCapabilityDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> WindDownCapability([FromBody] ReportWindDownCapabilityRequest request, CancellationToken ct)
    {
        var entity = await _service.EnsureConfigPublicAsync(GetUserId(), ct);
        var tzId = string.IsNullOrWhiteSpace(entity.Timezone) ? "Europe/Athens" : entity.Timezone;
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(tzId); }
        catch { tz = TimeZoneInfo.Utc; }
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        return Success(_service.Wave2.BuildWindDownStatus(entity, localNow, request));
    }

    [HttpGet("guard")]
    [ProducesResponseType(typeof(ApiResponse<DeviceGuardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGuard(CancellationToken ct)
        => Success(await _service.GetGuardAsync(GetUserId(), ct));

    [HttpGet("problematic-apps")]
    [ProducesResponseType(typeof(ApiResponse<ProblematicAppsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProblematicApps(CancellationToken ct)
        => Success((await _service.GetGuardAsync(GetUserId(), ct)).ProblematicApps);

    [HttpPut("problematic-apps")]
    [ProducesResponseType(typeof(ApiResponse<ProblematicAppsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProblematicApps([FromBody] UpdateProblematicAppsRequest request, CancellationToken ct)
        => Success(await _service.UpdateProblematicAppsAsync(GetUserId(), request, ct), "Problematic apps list saved");

    [HttpPost("problematic-apps/packages")]
    [ProducesResponseType(typeof(ApiResponse<ProblematicAppsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertProblematicApp([FromBody] UpsertProblematicAppRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertProblematicAppAsync(GetUserId(), request, ct), "Problematic app saved");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("problematic-apps/packages/{packageName}")]
    [ProducesResponseType(typeof(ApiResponse<ProblematicAppsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteProblematicApp(string packageName, CancellationToken ct)
        => Success(await _service.RemoveProblematicAppAsync(GetUserId(), packageName, ct), "Problematic app removed");

    [HttpGet("banned-install")]
    [ProducesResponseType(typeof(ApiResponse<BannedInstallDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBannedInstall(CancellationToken ct)
        => Success((await _service.GetGuardAsync(GetUserId(), ct)).BannedInstall);

    [HttpPut("banned-install")]
    [ProducesResponseType(typeof(ApiResponse<BannedInstallDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateBannedInstall([FromBody] UpdateBannedInstallRequest request, CancellationToken ct)
        => Success(await _service.UpdateBannedInstallAsync(GetUserId(), request, ct), "Banned install list saved");

    [HttpPost("banned-install/packages")]
    [ProducesResponseType(typeof(ApiResponse<BannedInstallDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertBannedPackage([FromBody] UpsertBannedPackageRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertBannedPackageAsync(GetUserId(), request, ct), "Banned package saved");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("banned-install/packages/{packageName}")]
    [ProducesResponseType(typeof(ApiResponse<BannedInstallDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteBannedPackage(string packageName, CancellationToken ct)
        => Success(await _service.RemoveBannedPackageAsync(GetUserId(), packageName, ct), "Banned package removed");

    [HttpGet("adult-block")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdultBlock(CancellationToken ct)
        => Success((await _service.GetGuardAsync(GetUserId(), ct)).AdultBlock);

    [HttpPut("adult-block")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAdultBlock([FromBody] UpdateAdultBlockRequest request, CancellationToken ct)
        => Success(await _service.UpdateAdultBlockAsync(GetUserId(), request, ct), "Adult block list saved");

    [HttpPost("adult-block/domains")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddAdultDomain([FromBody] AdultBlockEntryRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.AddAdultDomainAsync(GetUserId(), request.Value, ct), "Domain added");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("adult-block/domains/{domain}")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAdultDomain(string domain, CancellationToken ct)
        => Success(await _service.RemoveAdultDomainAsync(GetUserId(), domain, ct), "Domain removed");

    [HttpPost("adult-block/keywords")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AddAdultKeyword([FromBody] AdultBlockEntryRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.AddAdultKeywordAsync(GetUserId(), request.Value, ct), "Keyword added");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("adult-block/keywords/{keyword}")]
    [ProducesResponseType(typeof(ApiResponse<AdultBlockDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAdultKeyword(string keyword, CancellationToken ct)
        => Success(await _service.RemoveAdultKeywordAsync(GetUserId(), keyword, ct), "Keyword removed");

    [HttpGet("private-dns")]
    [ProducesResponseType(typeof(ApiResponse<PrivateDnsSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrivateDns(CancellationToken ct)
        => Success((await _service.GetConfigAsync(GetUserId(), ct)).PrivateDns);

    [HttpPut("private-dns")]
    [ProducesResponseType(typeof(ApiResponse<PrivateDnsSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePrivateDns([FromBody] UpdatePrivateDnsRequest request, CancellationToken ct)
        => Success(await _service.UpdatePrivateDnsAsync(GetUserId(), request, ct), "Private DNS saved");

    [HttpGet("override-exit")]
    [ProducesResponseType(typeof(ApiResponse<OverrideExitSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverrideExit(CancellationToken ct)
        => Success((await _service.GetConfigAsync(GetUserId(), ct)).OverrideExit);

    [HttpPut("override-exit")]
    [ProducesResponseType(typeof(ApiResponse<OverrideExitSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateOverrideExit([FromBody] UpdateOverrideExitRequest request, CancellationToken ct)
        => Success(await _service.UpdateOverrideExitAsync(GetUserId(), request, ct), "Override exit saved");

    [HttpGet("overrides")]
    [ProducesResponseType(typeof(ApiResponse<List<PhoneLockOverrideDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListOverrides(CancellationToken ct)
        => Success(await _service.ListOverridesAsync(GetUserId(), ct));

    [HttpGet("overrides/status")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockOverrideStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> OverrideStatus(CancellationToken ct)
        => Success(await _service.GetOverrideStatusAsync(GetUserId(), ct));

    [HttpPost("overrides")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockOverrideStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordOverride([FromBody] PhoneLockOverrideRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.RecordOverrideAsync(GetUserId(), request, ct), "Override recorded");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
