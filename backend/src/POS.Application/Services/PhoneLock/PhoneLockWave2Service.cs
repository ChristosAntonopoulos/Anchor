using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.PhoneLock;
using POS.Application.Services.Day;
using POS.Core.Entities.PhoneLock;
using POS.Infrastructure.Data;

namespace POS.Application.Services.PhoneLock;

/// <summary>
/// Wave-2 hardcore lock features: physical keys, cooling-off, emergency pass,
/// mission alarm, focus sessions, friction/caps, habit price, wind-down helpers.
/// </summary>
public class PhoneLockWave2Service
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly MongoDbContext _context;
    private readonly UserDayClock _dayClock;
    private readonly ILogger<PhoneLockWave2Service> _logger;

    public PhoneLockWave2Service(
        MongoDbContext context,
        UserDayClock dayClock,
        ILogger<PhoneLockWave2Service> logger)
    {
        _context = context;
        _dayClock = dayClock;
        _logger = logger;
    }

    public async Task ApplyDuePendingAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var due = await _context.PhoneLockPendingChanges
            .Find(p => p.UserId == userId && p.Status == "pending" && p.AppliesAtUtc <= DateTime.UtcNow)
            .ToListAsync(ct);
        foreach (var pending in due)
        {
            try
            {
                var patch = JsonSerializer.Deserialize<UpdatePhoneLockConfigRequest>(pending.PatchJson, JsonOpts);
                if (patch != null)
                {
                    PhoneLockConfigMapper.ApplyPatch(config, patch, force: true);
                }
                pending.Status = "applied";
                pending.AppliedAtUtc = DateTime.UtcNow;
                pending.UpdatedAt = DateTime.UtcNow;
                await _context.PhoneLockPendingChanges.ReplaceOneAsync(p => p.Id == pending.Id, pending, cancellationToken: ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed applying pending phone-lock change {Id}", pending.Id);
            }
        }
    }

    public async Task<List<PendingChangeDto>> ListPendingAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _context.PhoneLockPendingChanges
            .Find(p => p.UserId == userId && p.Status == "pending")
            .SortBy(p => p.AppliesAtUtc)
            .ToListAsync(ct);
        return rows.Select(MapPending).ToList();
    }

    public async Task<List<PendingChangeDto>> CancelPendingAsync(string userId, string id, CancellationToken ct = default)
    {
        var row = await _context.PhoneLockPendingChanges
            .Find(p => p.UserId == userId && p.Id == id && p.Status == "pending")
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Pending change not found");
        row.Status = "cancelled";
        row.CancelledAtUtc = DateTime.UtcNow;
        row.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockPendingChanges.ReplaceOneAsync(p => p.Id == row.Id, row, cancellationToken: ct);
        return await ListPendingAsync(userId, ct);
    }

    public async Task<List<PendingChangeDto>> ApplyPendingNowAsync(
        string userId,
        string id,
        ApplyPendingOverrideRequest request,
        PhoneLockConfig config,
        CancellationToken ct = default)
    {
        if (!request.Override)
            throw new InvalidOperationException("Coordinator override required to apply early.");

        var row = await _context.PhoneLockPendingChanges
            .Find(p => p.UserId == userId && p.Id == id && p.Status == "pending")
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Pending change not found");

        var patch = JsonSerializer.Deserialize<UpdatePhoneLockConfigRequest>(row.PatchJson, JsonOpts)
            ?? throw new InvalidOperationException("Invalid pending patch");
        PhoneLockConfigMapper.ApplyPatch(config, patch, force: true);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);

        row.Status = "applied";
        row.AppliedAtUtc = DateTime.UtcNow;
        row.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockPendingChanges.ReplaceOneAsync(p => p.Id == row.Id, row, cancellationToken: ct);
        return await ListPendingAsync(userId, ct);
    }

    public async Task<(UpdatePhoneLockConfigRequest Immediate, UpdatePhoneLockConfigRequest? Loosen, List<string> ImmediateLabels, List<string> LoosenLabels)>
        SplitCoolingOffAsync(PhoneLockConfig config, UpdatePhoneLockConfigRequest request)
    {
        if (!config.CoolingOff.Enabled || request.OverrideCoolingOff)
        {
            return (request, null, new List<string> { "all" }, new List<string>());
        }

        var immediate = new UpdatePhoneLockConfigRequest();
        var loosen = new UpdatePhoneLockConfigRequest();
        var immediateLabels = new List<string>();
        var loosenLabels = new List<string>();

        void BoolToggle(string label, bool current, bool? next, Action<UpdatePhoneLockConfigRequest, bool> set)
        {
            if (!next.HasValue) return;
            if (current && !next.Value)
            {
                set(loosen, next.Value);
                loosenLabels.Add(label);
            }
            else
            {
                set(immediate, next.Value);
                immediateLabels.Add(label);
            }
        }

        BoolToggle("enabled", config.Enabled, request.Enabled, (r, v) => r.Enabled = v);
        BoolToggle("strictMode", config.StrictMode, request.StrictMode, (r, v) => r.StrictMode = v);

        if (request.Bedtime != null)
        {
            if (config.Bedtime.Enabled && !request.Bedtime.Enabled)
            {
                loosen.Bedtime = request.Bedtime;
                loosenLabels.Add("bedtime.off");
            }
            else
            {
                immediate.Bedtime = request.Bedtime;
                immediateLabels.Add("bedtime");
            }
        }

        if (request.MorningUntilChecklist != null)
        {
            if (config.MorningUntilChecklist.Enabled && !request.MorningUntilChecklist.Enabled)
            {
                loosen.MorningUntilChecklist = request.MorningUntilChecklist;
                loosenLabels.Add("morning.off");
            }
            else
            {
                immediate.MorningUntilChecklist = request.MorningUntilChecklist;
                immediateLabels.Add("morning");
            }
        }

        if (request.OnTrack != null)
        {
            if (config.OnTrack.Enabled && !request.OnTrack.Enabled)
            {
                loosen.OnTrack = request.OnTrack;
                loosenLabels.Add("onTrack.off");
            }
            else
            {
                immediate.OnTrack = request.OnTrack;
                immediateLabels.Add("onTrack");
            }
        }

        if (request.PhysicalKey != null)
        {
            if (config.PhysicalKey.Enabled && !request.PhysicalKey.Enabled)
            {
                loosen.PhysicalKey = request.PhysicalKey;
                loosenLabels.Add("physicalKey.off");
            }
            else
            {
                immediate.PhysicalKey = request.PhysicalKey;
                immediateLabels.Add("physicalKey");
            }
        }

        if (request.CoolingOff != null)
        {
            if (config.CoolingOff.Enabled && !request.CoolingOff.Enabled)
            {
                loosen.CoolingOff = request.CoolingOff;
                loosenLabels.Add("coolingOff.off");
            }
            else
            {
                immediate.CoolingOff = request.CoolingOff;
                immediateLabels.Add("coolingOff");
            }
        }

        if (request.EmergencyPass != null)
        {
            if (IsEmergencyPassLooser(config.EmergencyPass, request.EmergencyPass))
            {
                loosen.EmergencyPass = request.EmergencyPass;
                loosenLabels.Add("emergencyPass.loosen");
            }
            else
            {
                immediate.EmergencyPass = request.EmergencyPass;
                immediateLabels.Add("emergencyPass");
            }
        }

        if (request.MissionAlarm != null)
        {
            if (config.MissionAlarm.Enabled && !request.MissionAlarm.Enabled)
            {
                loosen.MissionAlarm = request.MissionAlarm;
                loosenLabels.Add("missionAlarm.off");
            }
            else
            {
                immediate.MissionAlarm = request.MissionAlarm;
                immediateLabels.Add("missionAlarm");
            }
        }

        if (request.FocusSession != null)
        {
            if (config.FocusSession.Enabled && !request.FocusSession.Enabled)
            {
                loosen.FocusSession = request.FocusSession;
                loosenLabels.Add("focusSession.off");
            }
            else
            {
                immediate.FocusSession = request.FocusSession;
                immediateLabels.Add("focusSession");
            }
        }

        if (request.Friction != null)
        {
            if (IsFrictionLooser(config.Friction, request.Friction))
            {
                loosen.Friction = request.Friction;
                loosenLabels.Add("friction.loosen");
            }
            else
            {
                immediate.Friction = request.Friction;
                immediateLabels.Add("friction");
            }
        }

        if (request.HabitPrice != null)
        {
            if (config.HabitPrice.Enabled && !request.HabitPrice.Enabled)
            {
                loosen.HabitPrice = request.HabitPrice;
                loosenLabels.Add("habitPrice.off");
            }
            else
            {
                immediate.HabitPrice = request.HabitPrice;
                immediateLabels.Add("habitPrice");
            }
        }

        if (request.WindDown != null)
        {
            if (config.WindDown.Enabled && !request.WindDown.Enabled)
            {
                loosen.WindDown = request.WindDown;
                loosenLabels.Add("windDown.off");
            }
            else
            {
                immediate.WindDown = request.WindDown;
                immediateLabels.Add("windDown");
            }
        }

        if (request.DailyCaps != null)
        {
            if (IsCapsLooser(config.DailyCaps, request.DailyCaps))
            {
                loosen.DailyCaps = request.DailyCaps;
                loosenLabels.Add("dailyCaps.loosen");
            }
            else
            {
                immediate.DailyCaps = request.DailyCaps;
                immediateLabels.Add("dailyCaps");
            }
        }

        if (request.Allowlist != null)
        {
            if (IsAllowlistLooser(config.Allowlist, request.Allowlist))
            {
                loosen.Allowlist = request.Allowlist;
                loosenLabels.Add("allowlist.loosen");
            }
            else
            {
                immediate.Allowlist = request.Allowlist;
                immediateLabels.Add("allowlist");
            }
        }

        if (request.PrivateDns != null)
        {
            var current = DeviceGuardMapper.MapPrivateDns(config.PrivateDns);
            var looser = (current.Enabled && !request.PrivateDns.Enabled)
                || (!string.Equals(current.Hostname, request.PrivateDns.Hostname, StringComparison.OrdinalIgnoreCase)
                    && current.Enabled);
            if (looser)
            {
                loosen.PrivateDns = request.PrivateDns;
                loosenLabels.Add("privateDns.loosen");
            }
            else
            {
                immediate.PrivateDns = request.PrivateDns;
                immediateLabels.Add("privateDns");
            }
        }

        if (request.OverrideExit != null)
        {
            var current = DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
            var looser = (current.Enabled && !request.OverrideExit.Enabled)
                || request.OverrideExit.CountdownSeconds < current.CountdownSeconds
                || request.OverrideExit.TempPauseMinutes > current.TempPauseMinutes
                || request.OverrideExit.MaxPausesPerDay > current.MaxPausesPerDay
                || request.OverrideExit.PermanentCoolingHours < current.PermanentCoolingHours
                || !string.Equals(current.PausePhrase, request.OverrideExit.PausePhrase, StringComparison.Ordinal)
                || !string.Equals(current.ReleasePhrase, request.OverrideExit.ReleasePhrase, StringComparison.Ordinal);
            if (looser)
            {
                loosen.OverrideExit = request.OverrideExit;
                loosenLabels.Add("overrideExit.loosen");
            }
            else
            {
                immediate.OverrideExit = request.OverrideExit;
                immediateLabels.Add("overrideExit");
            }
        }

        if (request.BannedInstall != null)
        {
            if (PhoneLockConfigMapper.IsBannedInstallLooser(config.BannedInstall, request.BannedInstall))
            {
                loosen.BannedInstall = request.BannedInstall;
                loosenLabels.Add("bannedInstall.loosen");
            }
            else
            {
                immediate.BannedInstall = request.BannedInstall;
                immediateLabels.Add("bannedInstall");
            }
        }

        if (request.AdultBlock != null)
        {
            if (PhoneLockConfigMapper.IsAdultBlockLooser(config.AdultBlock, request.AdultBlock))
            {
                loosen.AdultBlock = request.AdultBlock;
                loosenLabels.Add("adultBlock.loosen");
            }
            else
            {
                immediate.AdultBlock = request.AdultBlock;
                immediateLabels.Add("adultBlock");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Timezone))
        {
            immediate.Timezone = request.Timezone;
            immediateLabels.Add("timezone");
        }

        if (!string.IsNullOrWhiteSpace(request.DailyCapResetTime))
        {
            immediate.DailyCapResetTime = request.DailyCapResetTime;
            immediateLabels.Add("dailyCapResetTime");
        }

        if (request.Emergency != null)
        {
            // Escape settings stay immediate (bug escape); do not treat as loosen queue.
            immediate.Emergency = request.Emergency;
            immediateLabels.Add("emergency");
        }

        UpdatePhoneLockConfigRequest? loosenOut = loosenLabels.Count == 0 ? null : loosen;
        return (immediate, loosenOut, immediateLabels, loosenLabels);
    }

    public async Task<PendingChangeDto> QueueLoosenAsync(
        string userId,
        UpdatePhoneLockConfigRequest loosen,
        List<string> labels,
        PhoneLockConfig config,
        CancellationToken ct)
    {
        var days = Math.Clamp(config.CoolingOff.Days, 1, 30);
        var row = new PhoneLockPendingChange
        {
            UserId = userId,
            PatchJson = JsonSerializer.Serialize(loosen, JsonOpts),
            Summary = "Loosen: " + string.Join(", ", labels),
            QueuedAtUtc = DateTime.UtcNow,
            AppliesAtUtc = DateTime.UtcNow.AddDays(days),
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockPendingChanges.InsertOneAsync(row, cancellationToken: ct);
        return MapPending(row);
    }

    public async Task EnsureKeyAllowedAsync(string userId, PhoneLockConfig config, string? token, string purpose, CancellationToken ct)
    {
        if (!config.PhysicalKey.Enabled) return;
        if (purpose == "unlock" && !config.PhysicalKey.RequireForUnlock) return;
        if (purpose == "loosen" && !config.PhysicalKey.RequireForLoosen) return;
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Registered physical key (NFC/QR) required.");
        if (!await ValidateKeyTokenAsync(userId, token, ct))
            throw new InvalidOperationException("Physical key not recognized.");
    }

    public async Task<bool> ValidateKeyTokenAsync(string userId, string token, CancellationToken ct)
    {
        var normalized = NormalizeToken(token);
        if (string.IsNullOrEmpty(normalized)) return false;
        var key = await _context.PhoneLockKeys
            .Find(k => k.UserId == userId && k.Active && k.Token == normalized)
            .FirstOrDefaultAsync(ct);
        return key != null;
    }

    public async Task<List<PhoneLockKeyDto>> ListKeysAsync(string userId, CancellationToken ct = default)
    {
        var keys = await _context.PhoneLockKeys
            .Find(k => k.UserId == userId)
            .SortByDescending(k => k.CreatedAt)
            .ToListAsync(ct);
        return keys.Select(MapKey).ToList();
    }

    public async Task<PhoneLockKeyDto> RegisterKeyAsync(string userId, RegisterPhoneLockKeyRequest request, CancellationToken ct = default)
    {
        var kind = (request.Kind ?? "qr").Trim().ToLowerInvariant();
        if (kind is not ("qr" or "nfc"))
            throw new ArgumentException("kind must be qr or nfc");

        string token;
        if (kind == "nfc")
        {
            if (string.IsNullOrWhiteSpace(request.Token))
                throw new ArgumentException("NFC registration requires token (tag UID)");
            token = NormalizeToken(request.Token);
        }
        else if (!string.IsNullOrWhiteSpace(request.Token))
        {
            token = NormalizeToken(request.Token);
        }
        else
        {
            token = "ANCHORLOCK:" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        }

        var existing = await _context.PhoneLockKeys
            .Find(k => k.UserId == userId && k.Token == token)
            .FirstOrDefaultAsync(ct);
        if (existing != null)
        {
            existing.Active = true;
            existing.Label = string.IsNullOrWhiteSpace(request.Label) ? existing.Label : request.Label.Trim();
            existing.Kind = kind;
            existing.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockKeys.ReplaceOneAsync(k => k.Id == existing.Id, existing, cancellationToken: ct);
            return MapKey(existing);
        }

        var key = new PhoneLockKey
        {
            UserId = userId,
            Kind = kind,
            Label = string.IsNullOrWhiteSpace(request.Label)
                ? (kind == "nfc" ? "NFC tag" : "QR key")
                : request.Label.Trim(),
            Token = token,
            Active = true,
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockKeys.InsertOneAsync(key, cancellationToken: ct);
        return MapKey(key);
    }

    public async Task<PhoneLockKeyDto> RotateKeyAsync(string userId, string id, CancellationToken ct = default)
    {
        var key = await _context.PhoneLockKeys
            .Find(k => k.UserId == userId && k.Id == id)
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Key not found");
        if (key.Kind == "nfc")
            throw new InvalidOperationException("NFC keys cannot be rotated in-place; re-scan a new tag.");

        key.Token = "ANCHORLOCK:" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        key.RotatedAtUtc = DateTime.UtcNow;
        key.UpdatedAt = DateTime.UtcNow;
        key.Active = true;
        await _context.PhoneLockKeys.ReplaceOneAsync(k => k.Id == key.Id, key, cancellationToken: ct);
        return MapKey(key);
    }

    public async Task<List<PhoneLockKeyDto>> DeleteKeyAsync(string userId, string id, CancellationToken ct = default)
    {
        await _context.PhoneLockKeys.DeleteOneAsync(k => k.UserId == userId && k.Id == id, ct);
        return await ListKeysAsync(userId, ct);
    }

    public async Task<PrintableQrDto> GetPrintableQrAsync(string userId, string? keyId, CancellationToken ct = default)
    {
        PhoneLockKey? key;
        if (!string.IsNullOrWhiteSpace(keyId))
        {
            key = await _context.PhoneLockKeys
                .Find(k => k.UserId == userId && k.Id == keyId && k.Kind == "qr" && k.Active)
                .FirstOrDefaultAsync(ct);
        }
        else
        {
            key = await _context.PhoneLockKeys
                .Find(k => k.UserId == userId && k.Kind == "qr" && k.Active)
                .SortByDescending(k => k.CreatedAt)
                .FirstOrDefaultAsync(ct);
        }

        if (key == null)
        {
            var created = await RegisterKeyAsync(userId, new RegisterPhoneLockKeyRequest { Kind = "qr", Label = "Printable QR" }, ct);
            key = await _context.PhoneLockKeys.Find(k => k.Id == created.Id).FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Failed to create QR key");
        }

        var payload = key.Token;
        var url = "https://api.qrserver.com/v1/create-qr-code/?size=480x480&data="
            + Uri.EscapeDataString(payload);
        return new PrintableQrDto
        {
            KeyId = key.Id,
            Payload = payload,
            QrImageUrl = url,
            Label = key.Label
        };
    }

    public async Task<PhoneLockStatusDto?> UnlockWithKeyAsync(
        string userId,
        UnlockWithKeyRequest request,
        Func<string, ManualUnlockRequest, CancellationToken, Task<PhoneLockStatusDto>> unlock,
        CancellationToken ct)
    {
        if (!await ValidateKeyTokenAsync(userId, request.Token, ct))
            throw new InvalidOperationException("Physical key not recognized.");

        var purpose = (request.Purpose ?? "unlock").Trim().ToLowerInvariant();
        if (purpose == "mission_ack")
        {
            await AckMissionAlarmInternalAsync(userId, ct);
            return null;
        }

        return await unlock(userId, new ManualUnlockRequest
        {
            Override = true,
            Source = request.Source ?? "physical_key",
            KeyToken = NormalizeToken(request.Token)
        }, ct);
    }

    public async Task<EmergencyPassStatusDto> GetEmergencyPassStatusAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var weekKey = IsoWeekKey(localNow);
        var logs = await _context.PhoneLockEmergencyPassLogs
            .Find(l => l.UserId == userId && l.WeekKey == weekKey)
            .SortByDescending(l => l.UsedAtUtc)
            .ToListAsync(ct);
        var used = logs.Count;
        var perWeek = Math.Max(1, config.EmergencyPass.PerWeek);
        return new EmergencyPassStatusDto
        {
            Enabled = config.EmergencyPass.Enabled,
            WeekKey = weekKey,
            UsedCount = used,
            PerWeek = perWeek,
            Minutes = config.EmergencyPass.Minutes,
            Available = config.EmergencyPass.Enabled && used < perWeek,
            Log = logs.Select(l => new EmergencyPassLogDto
            {
                Id = l.Id,
                WeekKey = l.WeekKey,
                UsedAtUtc = l.UsedAtUtc,
                Minutes = l.Minutes,
                Source = l.Source,
                Note = l.Note
            }).ToList()
        };
    }

    public async Task<PhoneLockStatusDto> UseEmergencyPassAsync(
        string userId,
        UseEmergencyPassRequest request,
        PhoneLockConfig config,
        Func<string, ManualUnlockRequest, CancellationToken, Task<PhoneLockStatusDto>> unlock,
        Func<string, ManualLockRequest, CancellationToken, Task<PhoneLockStatusDto>> lockFn,
        CancellationToken ct)
    {
        if (!config.EmergencyPass.Enabled && !request.Override)
            throw new InvalidOperationException("Emergency pass is disabled.");

        var status = await GetEmergencyPassStatusAsync(userId, config, ct);
        if (!status.Available && !request.Override)
            throw new InvalidOperationException("No emergency pass left this week.");

        var minutes = Math.Clamp(config.EmergencyPass.Minutes, 1, 120);
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var log = new PhoneLockEmergencyPassLog
        {
            UserId = userId,
            WeekKey = IsoWeekKey(localNow),
            UsedAtUtc = DateTime.UtcNow,
            Minutes = minutes,
            Source = request.Source ?? "in_app",
            Note = request.Note,
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockEmergencyPassLogs.InsertOneAsync(log, cancellationToken: ct);

        // Unlock current lock, then re-lock after pass window by setting a short unlocked window via endsAt.
        await unlock(userId, new ManualUnlockRequest
        {
            Override = true,
            Source = "emergency_pass"
        }, ct);

        // Schedule end of pass by creating a deferred lock? For simplicity: unlock now and set ActiveLock ends for pass duration as "pass window" with inactive lock.
        // Client treats emergency pass as temporary unlock; after minutes, schedules re-apply via status sync.
        config = await _context.PhoneLockConfigs.Find(c => c.UserId == userId).FirstOrDefaultAsync(ct) ?? config;
        config.ActiveLock = new ActiveLockState
        {
            Active = false,
            Reason = $"Emergency pass ({minutes} min)",
            Source = "emergency_pass",
            StartedAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddMinutes(minutes),
            ManualOverrideUnlock = true,
            UntilChecklistDone = false
        };
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);

        await LogEventAsync(userId, "emergency_pass", localNow.ToString("yyyy-MM-dd"), new { minutes, log.Id }, ct);
        return await unlock(userId, new ManualUnlockRequest { Override = true, Source = "emergency_pass" }, ct);
    }

    public async Task<ActiveFocusDto> StartFocusAsync(string userId, StartFocusRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        if (!config.FocusSession.Enabled)
            throw new InvalidOperationException("Focus sessions are disabled.");

        var minutes = request.Minutes is > 0
            ? Math.Clamp(request.Minutes.Value, 5, 240)
            : Math.Clamp(config.FocusSession.DefaultMinutes, 5, 240);

        // End any prior active session
        var prior = await _context.PhoneLockFocusSessions
            .Find(s => s.UserId == userId && s.Status == "active")
            .ToListAsync(ct);
        foreach (var s in prior)
        {
            s.Status = "cancelled";
            s.EndedAtUtc = DateTime.UtcNow;
            s.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockFocusSessions.ReplaceOneAsync(x => x.Id == s.Id, s, cancellationToken: ct);
        }

        var session = new PhoneLockFocusSession
        {
            UserId = userId,
            StartedAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddMinutes(minutes),
            Minutes = minutes,
            Status = "active",
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockFocusSessions.InsertOneAsync(session, cancellationToken: ct);

        config.ActiveFocus = new ActiveFocusState
        {
            SessionId = session.Id,
            Active = true,
            StartedAtUtc = session.StartedAtUtc,
            EndsAtUtc = session.EndsAtUtc,
            Minutes = minutes
        };
        config.ActiveLock = new ActiveLockState
        {
            Active = true,
            Reason = $"Focus session ({minutes} min)",
            Source = "focus_session",
            StartedAtUtc = DateTime.UtcNow,
            EndsAtUtc = session.EndsAtUtc,
            UntilChecklistDone = false
        };
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return MapFocus(config.ActiveFocus);
    }

    public async Task<ActiveFocusDto?> EndFocusAsync(string userId, EndFocusRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        var session = await GetActiveFocusEntityAsync(userId, config, ct);
        if (session == null) return null;

        session.Status = "completed";
        session.FinishedNote = request.FinishedNote?.Trim();
        session.EndedAtUtc = DateTime.UtcNow;
        session.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockFocusSessions.ReplaceOneAsync(s => s.Id == session.Id, session, cancellationToken: ct);

        if (config.ActiveLock?.Source == "focus_session")
        {
            config.ActiveLock.Active = false;
            config.ActiveLock.EndsAtUtc = DateTime.UtcNow;
        }
        config.ActiveFocus = null;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);

        var tz = await ResolveTzAsync(config, userId, ct);
        var localDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("yyyy-MM-dd");
        await LogEventAsync(userId, "focus_end", localDate, new { session.Id, session.FinishedNote }, ct);
        return new ActiveFocusDto { Active = false, SessionId = session.Id, Minutes = session.Minutes };
    }

    public async Task<ActiveFocusDto?> FailFocusAsync(string userId, FailFocusRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        var session = await GetActiveFocusEntityAsync(userId, config, ct);
        if (session == null) return null;

        session.Status = "failed";
        session.FailedPackage = request.PackageName?.Trim();
        session.EndedAtUtc = DateTime.UtcNow;
        session.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockFocusSessions.ReplaceOneAsync(s => s.Id == session.Id, session, cancellationToken: ct);

        // Lock for the rest of the block
        var remaining = Math.Max(1, (int)Math.Ceiling((session.EndsAtUtc - DateTime.UtcNow).TotalMinutes));
        config.ActiveLock = new ActiveLockState
        {
            Active = true,
            Reason = "Focus broken — locked for rest of block",
            Source = "focus_fail",
            StartedAtUtc = DateTime.UtcNow,
            EndsAtUtc = session.EndsAtUtc,
            UntilChecklistDone = false
        };
        config.ActiveFocus = null;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);

        var tz = await ResolveTzAsync(config, userId, ct);
        var localDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("yyyy-MM-dd");
        await LogEventAsync(userId, "focus_fail", localDate, new { session.Id, session.FailedPackage, remaining }, ct);
        return MapFocus(new ActiveFocusState
        {
            SessionId = session.Id,
            Active = false,
            StartedAtUtc = session.StartedAtUtc,
            EndsAtUtc = session.EndsAtUtc,
            Minutes = session.Minutes
        });
    }

    public async Task<FrictionOpenResultDto> RecordFrictionOpenAsync(string userId, FrictionOpenRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        var pkg = (request.PackageName ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(pkg))
            throw new ArgumentException("packageName is required");

        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = PhoneLockService.CapLocalDate(localNow, config.DailyCapResetTime);
        var counters = await EnsureCountersAsync(userId, localDate, ct);

        counters.AppOpens.TryGetValue(pkg, out var opens);
        opens += 1;
        counters.AppOpens[pkg] = opens;
        counters.FrictionOpens.TryGetValue(pkg, out var frictionOpens);
        frictionOpens += 1;
        counters.FrictionOpens[pkg] = frictionOpens;
        counters.UpdatedAt = DateTime.UtcNow;

        var wait = Math.Min(
            config.Friction.MaxWaitSeconds,
            config.Friction.BaseWaitSeconds + (frictionOpens - 1) * config.Friction.IncrementSeconds);
        wait = Math.Max(0, wait);

        var appCapHit = config.Friction.EnforceCaps && opens > config.Friction.DailyAppOpenCap;
        var deviceCapHit = config.Friction.EnforceCaps && counters.DeviceUnlocks > config.Friction.DailyDeviceUnlockCap;

        if ((appCapHit || deviceCapHit) && config.Friction.Enabled)
        {
            counters.LockTriggered = true;
            config.ActiveLock = new ActiveLockState
            {
                Active = true,
                Reason = appCapHit ? $"Daily open cap for {pkg}" : "Daily device unlock cap",
                Source = "pickup_cap",
                StartedAtUtc = DateTime.UtcNow,
                EndsAtUtc = null,
                UntilChecklistDone = false
            };
            config.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        }

        await _context.PhoneLockDailyCounters.ReplaceOneAsync(
            c => c.Id == counters.Id, counters, new ReplaceOptions { IsUpsert = true }, ct);

        return new FrictionOpenResultDto
        {
            PackageName = pkg,
            OpenCount = opens,
            WaitSeconds = wait,
            CapHit = appCapHit,
            DeviceUnlockCapHit = deviceCapHit,
            Prompt = "Is this important?"
        };
    }

    public async Task<DailyCountersDto> RecordDeviceUnlockAsync(string userId, RecordDeviceUnlockRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = PhoneLockService.CapLocalDate(localNow, config.DailyCapResetTime);
        var counters = await EnsureCountersAsync(userId, localDate, ct);
        counters.DeviceUnlocks += 1;
        counters.UpdatedAt = DateTime.UtcNow;

        if (config.Friction.Enabled && config.Friction.EnforceCaps
            && counters.DeviceUnlocks > config.Friction.DailyDeviceUnlockCap)
        {
            counters.LockTriggered = true;
            config.ActiveLock = new ActiveLockState
            {
                Active = true,
                Reason = "Daily device unlock cap reached",
                Source = "pickup_cap",
                StartedAtUtc = DateTime.UtcNow,
                EndsAtUtc = null
            };
            config.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        }

        await _context.PhoneLockDailyCounters.ReplaceOneAsync(
            c => c.Id == counters.Id, counters, new ReplaceOptions { IsUpsert = true }, ct);

        return MapCounters(counters, config);
    }

    public async Task<DailyCountersDto> GetCountersAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = PhoneLockService.CapLocalDate(localNow, config.DailyCapResetTime);
        var counters = await EnsureCountersAsync(userId, localDate, ct);
        return MapCounters(counters, config);
    }

    public async Task<ConsequenceDto?> GetTodayConsequenceAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = localNow.ToString("yyyy-MM-dd");
        var row = await _context.PhoneLockConsequenceDays
            .Find(c => c.UserId == userId && c.LocalDate == localDate && c.Active)
            .FirstOrDefaultAsync(ct);
        return row == null ? null : MapConsequence(row);
    }

    public async Task EvaluateHabitPriceAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        if (!config.HabitPrice.Enabled) return;

        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var minutes = localNow.Hour * 60 + localNow.Minute;
        if (minutes < config.HabitPrice.EodMinutes) return;

        var sourceDate = localNow.Date.ToString("yyyy-MM-dd");
        var targetDate = localNow.Date.AddDays(1).ToString("yyyy-MM-dd");

        var existing = await _context.PhoneLockConsequenceDays
            .Find(c => c.UserId == userId && c.LocalDate == targetDate)
            .FirstOrDefaultAsync(ct);
        if (existing != null) return;

        var missedChecklist = await _context.BetterItems
            .Find(b => b.UserId == userId && b.Date == localNow.Date && !b.Completed)
            .ToListAsync(ct);

        // Discipline habits: incomplete toggles for today if present
        var missedHabits = new List<string>();
        try
        {
            var discipline = await _context.DisciplineEntries
                .Find(d => d.UserId == userId && d.Date == localNow.Date)
                .FirstOrDefaultAsync(ct);
            if (discipline?.Blocks != null)
            {
                foreach (var block in discipline.Blocks)
                {
                    foreach (var item in block.Items ?? new())
                    {
                        if (item.Type == POS.Core.Entities.Discipline.DisciplineItemType.Toggle
                            && item.ToggleValue != true
                            && !string.IsNullOrWhiteSpace(item.ItemName))
                        {
                            missedHabits.Add(item.ItemName);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Habit price discipline lookup skipped");
        }

        if (missedChecklist.Count == 0 && missedHabits.Count == 0) return;

        var row = new PhoneLockConsequenceDay
        {
            UserId = userId,
            LocalDate = targetDate,
            SourceDate = sourceDate,
            MissedChecklist = missedChecklist.Select(i => i.Title).Where(t => !string.IsNullOrWhiteSpace(t)).ToList(),
            MissedHabits = missedHabits,
            BedtimeEarlierMinutes = Math.Max(0, config.HabitPrice.BedtimeEarlierMinutes),
            CapsPercentReduction = Math.Clamp(config.HabitPrice.CapsPercentReduction, 0, 90),
            Summary = BuildConsequenceSummary(missedHabits, missedChecklist.Count, config),
            Active = true,
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockConsequenceDays.InsertOneAsync(row, cancellationToken: ct);
        _logger.LogInformation("Habit price consequence queued for {UserId} on {Date}", userId, targetDate);
    }

    public async Task AckMissionAlarmAsync(string userId, MissionAlarmAckRequest request, PhoneLockConfig config, CancellationToken ct)
    {
        if (!await ValidateKeyTokenAsync(userId, request.Token, ct))
            throw new InvalidOperationException("Mission alarm stop requires a registered key.");
        await AckMissionAlarmInternalAsync(userId, ct);
        await LogEventAsync(userId, "mission_alarm_ack", config.MissionAlarmAckLocalDate ?? "", new { source = request.Source }, ct);
    }

    public async Task<MissionAlarmStatusDto> GetMissionAlarmStatusAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = localNow.ToString("yyyy-MM-dd");
        return new MissionAlarmStatusDto
        {
            Enabled = config.MissionAlarm.Enabled,
            AlarmMinutes = config.MissionAlarm.AlarmMinutes,
            AckedToday = string.Equals(config.MissionAlarmAckLocalDate, localDate, StringComparison.Ordinal),
            Ringing = config.MissionAlarmRinging,
            LocalDate = localDate,
            ReRingMinutes = config.MissionAlarm.ReRingMinutes,
            SoundSeconds = config.MissionAlarm.SoundSeconds
        };
    }

    public async Task SetMissionAlarmRingingAsync(string userId, bool ringing, CancellationToken ct)
    {
        var config = await _context.PhoneLockConfigs.Find(c => c.UserId == userId).FirstOrDefaultAsync(ct);
        if (config == null) return;
        config.MissionAlarmRinging = ringing;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
    }

    public WindDownCapabilityDto BuildWindDownStatus(PhoneLockConfig config, DateTime localNow, ReportWindDownCapabilityRequest? report = null)
    {
        var minutes = localNow.Hour * 60 + localNow.Minute;
        var inWindow = config.WindDown.Enabled
            && PhoneLockService.InWindow(minutes, config.WindDown.StartMinutes, config.WindDown.EndMinutes);
        var missing = report?.Missing?.ToList() ?? new List<string>();
        if (report != null)
        {
            if (config.WindDown.Dnd && !report.DndAvailable) missing.Add("DND / notification policy access");
            if (config.WindDown.Dim && !report.DimAvailable) missing.Add("Write settings (screen dim)");
            if (config.WindDown.Greyscale && !report.GreyscaleAvailable)
                missing.Add("Secure settings / Accessibility color correction (greyscale)");
        }

        return new WindDownCapabilityDto
        {
            InWindow = inWindow,
            Enabled = config.WindDown.Enabled,
            DndAvailable = report?.DndAvailable ?? false,
            DimAvailable = report?.DimAvailable ?? false,
            GreyscaleAvailable = report?.GreyscaleAvailable ?? false,
            Missing = missing.Distinct().ToList(),
            Settings = PhoneLockConfigMapper.MapWindDown(config.WindDown)
        };
    }

    public static int EffectiveBedtimeStart(PhoneLockConfig config, ConsequenceDto? consequence)
    {
        var start = config.Bedtime.StartMinutes;
        if (consequence is { Active: true, BedtimeEarlierMinutes: > 0 })
        {
            start = (start - consequence.BedtimeEarlierMinutes + 24 * 60) % (24 * 60);
        }
        return start;
    }

    public static int EffectiveCapMinutes(int baseMinutes, ConsequenceDto? consequence)
    {
        if (consequence is not { Active: true, CapsPercentReduction: > 0 }) return baseMinutes;
        var reduced = (int)Math.Floor(baseMinutes * (100 - consequence.CapsPercentReduction) / 100.0);
        return Math.Max(1, reduced);
    }

    private async Task AckMissionAlarmInternalAsync(string userId, CancellationToken ct)
    {
        var config = await _context.PhoneLockConfigs.Find(c => c.UserId == userId).FirstOrDefaultAsync(ct);
        if (config == null) return;
        var tz = await ResolveTzAsync(config, userId, ct);
        var localDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("yyyy-MM-dd");
        config.MissionAlarmAckLocalDate = localDate;
        config.MissionAlarmRinging = false;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
    }

    private async Task<PhoneLockFocusSession?> GetActiveFocusEntityAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        if (config.ActiveFocus?.Active == true && !string.IsNullOrEmpty(config.ActiveFocus.SessionId))
        {
            var byId = await _context.PhoneLockFocusSessions
                .Find(s => s.Id == config.ActiveFocus.SessionId)
                .FirstOrDefaultAsync(ct);
            if (byId != null && byId.Status == "active")
            {
                if (byId.EndsAtUtc <= DateTime.UtcNow)
                {
                    byId.Status = "completed";
                    byId.EndedAtUtc = DateTime.UtcNow;
                    await _context.PhoneLockFocusSessions.ReplaceOneAsync(s => s.Id == byId.Id, byId, cancellationToken: ct);
                    config.ActiveFocus = null;
                    await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
                    return null;
                }
                return byId;
            }
        }

        return await _context.PhoneLockFocusSessions
            .Find(s => s.UserId == userId && s.Status == "active")
            .SortByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<PhoneLockDailyCounters> EnsureCountersAsync(string userId, string localDate, CancellationToken ct)
    {
        var existing = await _context.PhoneLockDailyCounters
            .Find(c => c.UserId == userId && c.LocalDate == localDate)
            .FirstOrDefaultAsync(ct);
        if (existing != null) return existing;
        var created = new PhoneLockDailyCounters
        {
            UserId = userId,
            LocalDate = localDate,
            CreatedAt = DateTime.UtcNow
        };
        await _context.PhoneLockDailyCounters.InsertOneAsync(created, cancellationToken: ct);
        return created;
    }

    private async Task LogEventAsync(string userId, string kind, string localDate, object payload, CancellationToken ct)
    {
        await _context.PhoneLockEventLogs.InsertOneAsync(new PhoneLockEventLog
        {
            UserId = userId,
            Kind = kind,
            LocalDate = localDate,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOpts),
            AtUtc = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        }, cancellationToken: ct);
    }

    private async Task<TimeZoneInfo> ResolveTzAsync(PhoneLockConfig config, string userId, CancellationToken ct)
    {
        var id = string.IsNullOrWhiteSpace(config.Timezone) ? "Europe/Athens" : config.Timezone;
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz)) return tz;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { return await _dayClock.GetTimeZoneInfoAsync(userId, ct); }
    }

    private static string NormalizeToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return string.Empty;
        var t = token.Trim();
        // NFC UIDs often colon-separated hex
        if (t.Contains(':') && !t.StartsWith("ANCHORLOCK", StringComparison.OrdinalIgnoreCase))
            t = t.Replace(":", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        return t.ToUpperInvariant();
    }

    private static string IsoWeekKey(DateTime localDate)
    {
        var cal = CultureInfo.InvariantCulture.Calendar;
        var week = cal.GetWeekOfYear(localDate, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        return $"{localDate.Year}-W{week:D2}";
    }

    private static bool IsEmergencyPassLooser(EmergencyPassSettings cur, EmergencyPassSettingsDto next)
    {
        if (cur.Enabled && !next.Enabled) return true;
        if (next.Minutes > cur.Minutes) return true;
        if (next.PerWeek > cur.PerWeek) return true;
        return false;
    }

    private static bool IsFrictionLooser(FrictionSettings cur, FrictionSettingsDto next)
    {
        if (cur.Enabled && !next.Enabled) return true;
        if (next.BaseWaitSeconds < cur.BaseWaitSeconds) return true;
        if (next.DailyDeviceUnlockCap > cur.DailyDeviceUnlockCap) return true;
        if (next.DailyAppOpenCap > cur.DailyAppOpenCap) return true;
        if (cur.EnforceCaps && !next.EnforceCaps) return true;
        return false;
    }

    private static bool IsCapsLooser(List<DailyAppCap> cur, List<DailyAppCapDto> next)
    {
        foreach (var n in next)
        {
            var existing = cur.FirstOrDefault(c =>
                string.Equals(c.PackageName, n.PackageName, StringComparison.OrdinalIgnoreCase));
            if (existing == null) continue; // new cap is tightening
            if (n.MinutesPerDay > existing.MinutesPerDay) return true;
        }
        // Removing a cap is loosening
        foreach (var c in cur)
        {
            if (next.All(n => !string.Equals(n.PackageName, c.PackageName, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    private static bool IsAllowlistLooser(List<PhoneLockAllowlistEntry> cur, List<AllowlistEntryDto> next)
    {
        foreach (var n in next)
        {
            if (cur.All(c => !string.Equals(c.PackageName, n.PackageName, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    private static string BuildConsequenceSummary(List<string> habits, int checklistCount, PhoneLockConfig config)
    {
        var parts = new List<string>();
        if (checklistCount > 0) parts.Add($"{checklistCount} checklist left");
        if (habits.Count > 0) parts.Add($"{habits.Count} habits missed");
        var price = new List<string>();
        if (config.HabitPrice.BedtimeEarlierMinutes > 0)
            price.Add($"+{config.HabitPrice.BedtimeEarlierMinutes}m earlier bedtime");
        if (config.HabitPrice.CapsPercentReduction > 0)
            price.Add($"caps −{config.HabitPrice.CapsPercentReduction}%");
        return string.Join(" · ", parts) + (price.Count > 0 ? " → " + string.Join(", ", price) : "");
    }

    private static PendingChangeDto MapPending(PhoneLockPendingChange p) => new()
    {
        Id = p.Id,
        Summary = p.Summary,
        PatchJson = p.PatchJson,
        QueuedAtUtc = p.QueuedAtUtc,
        AppliesAtUtc = p.AppliesAtUtc,
        CountdownSeconds = Math.Max(0, (int)Math.Ceiling((p.AppliesAtUtc - DateTime.UtcNow).TotalSeconds)),
        Status = p.Status
    };

    private static PhoneLockKeyDto MapKey(PhoneLockKey k)
    {
        var hint = k.Token.Length <= 8
            ? k.Token
            : k.Token[..4] + "…" + k.Token[^4..];
        return new PhoneLockKeyDto
        {
            Id = k.Id,
            Kind = k.Kind,
            Label = k.Label,
            TokenHint = hint,
            Active = k.Active,
            CreatedAt = k.CreatedAt,
            RotatedAtUtc = k.RotatedAtUtc
        };
    }

    public static ActiveFocusDto MapFocus(ActiveFocusState s)
    {
        var rem = (int)Math.Ceiling((s.EndsAtUtc - DateTime.UtcNow).TotalSeconds);
        return new ActiveFocusDto
        {
            SessionId = s.SessionId,
            Active = s.Active && rem > 0,
            StartedAtUtc = s.StartedAtUtc,
            EndsAtUtc = s.EndsAtUtc,
            Minutes = s.Minutes,
            RemainingSeconds = Math.Max(0, rem)
        };
    }

    private static DailyCountersDto MapCounters(PhoneLockDailyCounters c, PhoneLockConfig config) => new()
    {
        LocalDate = c.LocalDate,
        DeviceUnlocks = c.DeviceUnlocks,
        DeviceUnlockCap = config.Friction.DailyDeviceUnlockCap,
        AppOpens = new Dictionary<string, int>(c.AppOpens, StringComparer.OrdinalIgnoreCase),
        AppOpenCap = config.Friction.DailyAppOpenCap,
        LockTriggered = c.LockTriggered
    };

    private static ConsequenceDto MapConsequence(PhoneLockConsequenceDay c) => new()
    {
        LocalDate = c.LocalDate,
        SourceDate = c.SourceDate,
        MissedHabits = c.MissedHabits,
        MissedChecklist = c.MissedChecklist,
        BedtimeEarlierMinutes = c.BedtimeEarlierMinutes,
        CapsPercentReduction = c.CapsPercentReduction,
        Summary = c.Summary,
        Active = c.Active
    };
}

/// <summary>Shared patch application for cooling-off immediate/queued updates.</summary>
public static class PhoneLockConfigMapper
{
    public static void ApplyPatch(PhoneLockConfig config, UpdatePhoneLockConfigRequest request, bool force)
    {
        _ = force;
        if (request.Enabled.HasValue) config.Enabled = request.Enabled.Value;
        if (request.StrictMode.HasValue) config.StrictMode = request.StrictMode.Value;
        if (!string.IsNullOrWhiteSpace(request.Timezone)) config.Timezone = request.Timezone.Trim();
        if (request.Bedtime != null)
        {
            config.Bedtime = new PhoneLockScheduleWindow
            {
                Enabled = request.Bedtime.Enabled,
                StartMinutes = request.Bedtime.StartMinutes,
                EndMinutes = request.Bedtime.EndMinutes,
                ActiveDays = request.Bedtime.ActiveDays ?? new()
            };
        }
        if (request.MorningUntilChecklist != null)
        {
            config.MorningUntilChecklist = new PhoneLockToggleSchedule
            {
                Enabled = request.MorningUntilChecklist.Enabled,
                StartMinutes = request.MorningUntilChecklist.StartMinutes,
                EndMinutes = request.MorningUntilChecklist.EndMinutes
            };
        }
        if (request.OnTrack != null)
        {
            config.OnTrack = new OnTrackSettings
            {
                Enabled = request.OnTrack.Enabled,
                StartMinutes = request.OnTrack.StartMinutes,
                EndMinutes = request.OnTrack.EndMinutes,
                ActiveDays = request.OnTrack.ActiveDays ?? new(),
                IntervalMinutes = Math.Max(1, request.OnTrack.IntervalMinutes),
                MissThreshold = Math.Max(1, request.OnTrack.MissThreshold),
                LockMinutesAfterMiss = Math.Max(1, request.OnTrack.LockMinutesAfterMiss),
                MissAfterSeconds = Math.Max(15, request.OnTrack.MissAfterSeconds)
            };
        }
        if (request.DailyCaps != null)
        {
            config.DailyCaps = request.DailyCaps.Select(d => new DailyAppCap
            {
                Id = string.IsNullOrWhiteSpace(d.Id) ? Guid.NewGuid().ToString("N") : d.Id,
                PackageName = d.PackageName,
                Label = d.Label,
                MinutesPerDay = d.MinutesPerDay
            }).ToList();
        }
        if (!string.IsNullOrWhiteSpace(request.DailyCapResetTime))
            config.DailyCapResetTime = request.DailyCapResetTime.Trim();
        if (request.Emergency != null)
        {
            config.Emergency = new EmergencyEscapeSettings
            {
                HoldSeconds = Math.Clamp(request.Emergency.HoldSeconds, 3, 60),
                Code = request.Emergency.Code?.Trim() ?? string.Empty
            };
        }
        if (request.PhysicalKey != null)
        {
            config.PhysicalKey = new PhysicalKeySettings
            {
                Enabled = request.PhysicalKey.Enabled,
                RequireForUnlock = request.PhysicalKey.RequireForUnlock,
                RequireForLoosen = request.PhysicalKey.RequireForLoosen,
                AllowEmergencyEscape = request.PhysicalKey.AllowEmergencyEscape
            };
        }
        if (request.CoolingOff != null)
        {
            config.CoolingOff = new CoolingOffSettings
            {
                Enabled = request.CoolingOff.Enabled,
                Days = Math.Clamp(request.CoolingOff.Days, 1, 30)
            };
        }
        if (request.EmergencyPass != null)
        {
            config.EmergencyPass = new EmergencyPassSettings
            {
                Enabled = request.EmergencyPass.Enabled,
                Minutes = Math.Clamp(request.EmergencyPass.Minutes, 1, 120),
                PerWeek = Math.Clamp(request.EmergencyPass.PerWeek, 1, 7)
            };
        }
        if (request.MissionAlarm != null)
        {
            config.MissionAlarm = new MissionAlarmSettings
            {
                Enabled = request.MissionAlarm.Enabled,
                AlarmMinutes = Math.Clamp(request.MissionAlarm.AlarmMinutes, 0, 24 * 60 - 1),
                ReRingMinutes = Math.Clamp(request.MissionAlarm.ReRingMinutes, 1, 60),
                SoundSeconds = Math.Clamp(request.MissionAlarm.SoundSeconds, 2, 30)
            };
        }
        if (request.FocusSession != null)
        {
            config.FocusSession = new FocusSessionSettings
            {
                Enabled = request.FocusSession.Enabled,
                DefaultMinutes = Math.Clamp(request.FocusSession.DefaultMinutes, 5, 240)
            };
        }
        if (request.Friction != null)
        {
            config.Friction = new FrictionSettings
            {
                Enabled = request.Friction.Enabled,
                BaseWaitSeconds = Math.Clamp(request.Friction.BaseWaitSeconds, 0, 120),
                IncrementSeconds = Math.Clamp(request.Friction.IncrementSeconds, 0, 60),
                MaxWaitSeconds = Math.Clamp(request.Friction.MaxWaitSeconds, 1, 300),
                FrictionPackages = (request.Friction.FrictionPackages ?? new())
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => p.Trim().ToLowerInvariant())
                    .Distinct()
                    .ToList(),
                DailyDeviceUnlockCap = Math.Clamp(request.Friction.DailyDeviceUnlockCap, 1, 500),
                DailyAppOpenCap = Math.Clamp(request.Friction.DailyAppOpenCap, 1, 500),
                EnforceCaps = request.Friction.EnforceCaps
            };
        }
        if (request.HabitPrice != null)
        {
            config.HabitPrice = new HabitPriceSettings
            {
                Enabled = request.HabitPrice.Enabled,
                BedtimeEarlierMinutes = Math.Clamp(request.HabitPrice.BedtimeEarlierMinutes, 0, 180),
                CapsPercentReduction = Math.Clamp(request.HabitPrice.CapsPercentReduction, 0, 90),
                EodMinutes = Math.Clamp(request.HabitPrice.EodMinutes, 0, 24 * 60 - 1)
            };
        }
        if (request.WindDown != null)
        {
            config.WindDown = new WindDownSettings
            {
                Enabled = request.WindDown.Enabled,
                StartMinutes = Math.Clamp(request.WindDown.StartMinutes, 0, 24 * 60 - 1),
                EndMinutes = Math.Clamp(request.WindDown.EndMinutes, 0, 24 * 60 - 1),
                Dnd = request.WindDown.Dnd,
                Dim = request.WindDown.Dim,
                Greyscale = request.WindDown.Greyscale,
                DimBrightness = Math.Clamp(request.WindDown.DimBrightness, 0.01f, 1f)
            };
        }
        if (request.Allowlist != null)
        {
            // Allowlist merge is handled by PhoneLockService callers when needed.
        }
        if (request.PrivateDns != null)
            config.PrivateDns = DeviceGuardMapper.FromPrivateDnsDto(request.PrivateDns);
        if (request.OverrideExit != null)
            config.OverrideExit = DeviceGuardMapper.FromOverrideExitDto(request.OverrideExit);
        if (request.BannedInstall != null)
        {
            config.BannedInstall = new BannedInstallSettings
            {
                Enabled = request.BannedInstall.Enabled,
                AutoRemove = request.BannedInstall.AutoRemove,
                Packages = (request.BannedInstall.Packages ?? new())
                    .Where(p => !string.IsNullOrWhiteSpace(p.PackageName))
                    .Select(p => new BannedInstallPackage
                    {
                        PackageName = DeviceGuardMapper.NormalizePackage(p.PackageName),
                        Label = string.IsNullOrWhiteSpace(p.Label) ? p.PackageName.Trim() : p.Label.Trim(),
                        Aliases = DeviceGuardMapper.NormalizeList(p.Aliases),
                        PlaySearchTerms = (p.PlaySearchTerms ?? new()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList(),
                        Enabled = p.Enabled,
                        Builtin = p.Builtin
                    })
                    .GroupBy(p => p.PackageName, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList()
            };
        }
        if (request.AdultBlock != null)
        {
            config.AdultBlock = new AdultBlockSettings
            {
                Enabled = request.AdultBlock.Enabled,
                Domains = (request.AdultBlock.Domains ?? new()).Select(DeviceGuardMapper.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToList(),
                Keywords = DeviceGuardMapper.NormalizeList(request.AdultBlock.Keywords),
                BrowserPackages = DeviceGuardMapper.NormalizeList(request.AdultBlock.BrowserPackages)
            };
        }
    }

    public static bool IsBannedInstallLooser(BannedInstallSettings? current, BannedInstallDto next)
    {
        current ??= DeviceGuardMapper.DefaultBannedInstall();
        if (current.Enabled && !next.Enabled) return true;
        if (current.AutoRemove && !next.AutoRemove) return true;
        var currentPkgs = (current.Packages ?? new())
            .Where(p => p.Enabled)
            .SelectMany(p => new[] { p.PackageName }.Concat(p.Aliases ?? new()))
            .Select(DeviceGuardMapper.NormalizePackage)
            .Where(p => p.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nextPkgs = (next.Packages ?? new())
            .Where(p => p.Enabled)
            .SelectMany(p => new[] { p.PackageName }.Concat(p.Aliases ?? new()))
            .Select(DeviceGuardMapper.NormalizePackage)
            .Where(p => p.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return currentPkgs.Any(p => !nextPkgs.Contains(p));
    }

    public static bool IsAdultBlockLooser(AdultBlockSettings? current, AdultBlockDto next)
    {
        current ??= DeviceGuardMapper.DefaultAdultBlock();
        if (current.Enabled && !next.Enabled) return true;
        var currentDomains = (current.Domains ?? new()).Select(DeviceGuardMapper.NormalizeDomain).Where(d => d.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nextDomains = (next.Domains ?? new()).Select(DeviceGuardMapper.NormalizeDomain).Where(d => d.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (currentDomains.Any(d => !nextDomains.Contains(d))) return true;
        var currentKeys = DeviceGuardMapper.NormalizeList(current.Keywords).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nextKeys = DeviceGuardMapper.NormalizeList(next.Keywords).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return currentKeys.Any(k => !nextKeys.Contains(k));
    }

    public static PhysicalKeySettingsDto MapPhysicalKey(PhysicalKeySettings s) => new()
    {
        Enabled = s.Enabled,
        RequireForUnlock = s.RequireForUnlock,
        RequireForLoosen = s.RequireForLoosen,
        AllowEmergencyEscape = s.AllowEmergencyEscape
    };

    public static CoolingOffSettingsDto MapCoolingOff(CoolingOffSettings s) => new()
    {
        Enabled = s.Enabled,
        Days = s.Days
    };

    public static EmergencyPassSettingsDto MapEmergencyPass(EmergencyPassSettings s) => new()
    {
        Enabled = s.Enabled,
        Minutes = s.Minutes,
        PerWeek = s.PerWeek
    };

    public static MissionAlarmSettingsDto MapMissionAlarm(MissionAlarmSettings s) => new()
    {
        Enabled = s.Enabled,
        AlarmMinutes = s.AlarmMinutes,
        ReRingMinutes = s.ReRingMinutes,
        SoundSeconds = s.SoundSeconds
    };

    public static FocusSessionSettingsDto MapFocusSession(FocusSessionSettings s) => new()
    {
        Enabled = s.Enabled,
        DefaultMinutes = s.DefaultMinutes
    };

    public static FrictionSettingsDto MapFriction(FrictionSettings s) => new()
    {
        Enabled = s.Enabled,
        BaseWaitSeconds = s.BaseWaitSeconds,
        IncrementSeconds = s.IncrementSeconds,
        MaxWaitSeconds = s.MaxWaitSeconds,
        FrictionPackages = s.FrictionPackages.ToList(),
        DailyDeviceUnlockCap = s.DailyDeviceUnlockCap,
        DailyAppOpenCap = s.DailyAppOpenCap,
        EnforceCaps = s.EnforceCaps
    };

    public static HabitPriceSettingsDto MapHabitPrice(HabitPriceSettings s) => new()
    {
        Enabled = s.Enabled,
        BedtimeEarlierMinutes = s.BedtimeEarlierMinutes,
        CapsPercentReduction = s.CapsPercentReduction,
        EodMinutes = s.EodMinutes
    };

    public static WindDownSettingsDto MapWindDown(WindDownSettings s) => new()
    {
        Enabled = s.Enabled,
        StartMinutes = s.StartMinutes,
        EndMinutes = s.EndMinutes,
        Dnd = s.Dnd,
        Dim = s.Dim,
        Greyscale = s.Greyscale,
        DimBrightness = s.DimBrightness
    };
}
