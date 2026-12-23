using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.PhoneLock;
using POS.Application.Services.Day;
using POS.Core.Entities.BetterToday;
using POS.Core.Entities.PhoneLock;
using POS.Infrastructure.Data;

namespace POS.Application.Services.PhoneLock;

public class PhoneLockService
{
    private readonly MongoDbContext _context;
    private readonly UserDayClock _dayClock;
    private readonly PhoneLockWave2Service _wave2;
    private readonly ILogger<PhoneLockService> _logger;

    public PhoneLockService(
        MongoDbContext context,
        UserDayClock dayClock,
        PhoneLockWave2Service wave2,
        ILogger<PhoneLockService> logger)
    {
        _context = context;
        _dayClock = dayClock;
        _wave2 = wave2;
        _logger = logger;
    }

    public async Task<PhoneLockConfigDto> GetConfigAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        await _wave2.ApplyDuePendingAsync(userId, config, ct);
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return await ToDtoAsync(config, userId, ct);
    }

    public async Task<ConfigUpdateResultDto> UpdateConfigAsync(
        string userId,
        UpdatePhoneLockConfigRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        await _wave2.ApplyDuePendingAsync(userId, config, ct);

        var (immediate, loosen, immediateLabels, loosenLabels) =
            await _wave2.SplitCoolingOffAsync(config, request);

        if (loosen != null && loosenLabels.Count > 0)
        {
            if (config.PhysicalKey.Enabled && config.PhysicalKey.RequireForLoosen && !request.OverrideCoolingOff)
            {
                await _wave2.EnsureKeyAllowedAsync(userId, config, request.KeyToken, "loosen", ct);
            }
        }

        // Apply immediate (tightening / non-loosen) fields
        PhoneLockConfigMapper.ApplyPatch(config, immediate, force: true);
        if (immediate.Allowlist != null)
            config.Allowlist = MergeAllowlist(immediate.Allowlist);

        var queued = new List<PendingChangeDto>();
        if (loosen != null && loosenLabels.Count > 0)
        {
            queued.Add(await _wave2.QueueLoosenAsync(userId, loosen, loosenLabels, config, ct));
        }

        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        _logger.LogInformation(
            "Phone lock config updated for {UserId} enabled={Enabled} immediate={Immediate} queued={Queued}",
            userId, config.Enabled, string.Join(',', immediateLabels), string.Join(',', loosenLabels));

        var pending = await _wave2.ListPendingAsync(userId, ct);
        return new ConfigUpdateResultDto
        {
            Config = await ToDtoAsync(config, userId, ct),
            Pending = pending,
            AppliedImmediately = immediateLabels,
            QueuedLoosen = loosenLabels,
            RequiresPhysicalKey = config.PhysicalKey.Enabled && config.PhysicalKey.RequireForLoosen
        };
    }

    public async Task<PhoneLockStatusDto> GetStatusAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        await _wave2.ApplyDuePendingAsync(userId, config, ct);
        await _wave2.EvaluateHabitPriceAsync(userId, config, ct);

        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = CapLocalDate(localNow, config.DailyCapResetTime);
        var checklist = await GetChecklistAsync(userId, localNow.Date, ct);
        var consequence = await _wave2.GetTodayConsequenceAsync(userId, config, ct);
        RefreshActiveLock(config, checklist.Remaining);
        if (config.Enabled)
        {
            MaybeApplySchedules(config, localNow, checklist.Remaining, consequence);
        }

        // Emergency pass window expiry → re-lock bedtime/schedules on next pass
        if (config.ActiveLock?.Source == "emergency_pass"
            && config.ActiveLock.ManualOverrideUnlock
            && config.ActiveLock.EndsAtUtc.HasValue
            && config.ActiveLock.EndsAtUtc.Value <= DateTime.UtcNow)
        {
            config.ActiveLock.ManualOverrideUnlock = false;
        }

        var caps = await BuildUsageVsCapAsync(userId, config, localDate, consequence, ct);
        var capLocked = caps.Apps.Where(a => a.CapHit).Select(a => a.PackageName).ToList();

        await ApplyDuePermanentReleaseAsync(userId, config, ct);
        var pauseUntil = await GetOverridePauseUntilAsync(userId, ct);
        var pauseActive = pauseUntil.HasValue && pauseUntil.Value > DateTime.UtcNow;

        var active = IsLockEffectivelyActive(config, checklist.Remaining) && !pauseActive;
        var remainingSeconds = RemainingSeconds(config.ActiveLock);
        var pending = await _wave2.ListPendingAsync(userId, ct);
        var counters = await _wave2.GetCountersAsync(userId, config, ct);
        var mission = await _wave2.GetMissionAlarmStatusAsync(userId, config, ct);

        // Persist schedule-driven / expiry mutations only.
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);

        return new PhoneLockStatusDto
        {
            LockActive = active,
            Reason = active ? (config.ActiveLock?.Reason ?? "Phone lock") : string.Empty,
            Source = active ? (config.ActiveLock?.Source ?? string.Empty) : string.Empty,
            RemainingSeconds = remainingSeconds,
            UntilChecklistDone = config.ActiveLock?.UntilChecklistDone == true,
            ChecklistRemaining = checklist.Remaining,
            ChecklistTitles = checklist.Titles,
            StrictMode = config.StrictMode,
            Enabled = config.Enabled,
            AllowlistPackages = config.Allowlist.Select(a => a.PackageName).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            CapLockedPackages = capLocked,
            Emergency = new EmergencyEscapeDto
            {
                HoldSeconds = config.Emergency.HoldSeconds,
                Code = config.Emergency.Code
            },
            OnTrack = MapOnTrackDto(config.OnTrack),
            LocalDate = localDate,
            Timezone = config.Timezone,
            PhysicalKey = PhoneLockConfigMapper.MapPhysicalKey(config.PhysicalKey),
            CoolingOff = PhoneLockConfigMapper.MapCoolingOff(config.CoolingOff),
            EmergencyPass = PhoneLockConfigMapper.MapEmergencyPass(config.EmergencyPass),
            MissionAlarm = PhoneLockConfigMapper.MapMissionAlarm(config.MissionAlarm),
            FocusSession = PhoneLockConfigMapper.MapFocusSession(config.FocusSession),
            Friction = PhoneLockConfigMapper.MapFriction(config.Friction),
            HabitPrice = PhoneLockConfigMapper.MapHabitPrice(config.HabitPrice),
            WindDown = PhoneLockConfigMapper.MapWindDown(config.WindDown),
            ActiveFocus = config.ActiveFocus == null ? null : PhoneLockWave2Service.MapFocus(config.ActiveFocus),
            Pending = pending,
            TodayConsequence = consequence,
            Counters = counters,
            MissionAlarmStatus = mission,
            RequirePhysicalKeyForUnlock = config.PhysicalKey.Enabled && config.PhysicalKey.RequireForUnlock,
            WindDownStatus = _wave2.BuildWindDownStatus(config, localNow),
            BannedInstall = DeviceGuardMapper.MapBanned(config.BannedInstall),
            AdultBlock = DeviceGuardMapper.MapAdult(config.AdultBlock),
            PrivateDns = DeviceGuardMapper.MapPrivateDns(config.PrivateDns),
            OverrideExit = DeviceGuardMapper.MapOverrideExit(config.OverrideExit),
            ProblematicApps = DeviceGuardMapper.MapProblematic(config.ProblematicApps),
            OverridePauseActive = await IsOverridePauseActiveAsync(userId, ct),
            OverridePauseUntilUtc = await GetOverridePauseUntilAsync(userId, ct)
        };
    }

    public async Task<PhoneLockStatusDto> ManualLockAsync(
        string userId,
        ManualLockRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var minutes = request.Minutes;
        config.ActiveLock = new ActiveLockState
        {
            Active = true,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Manual lock" : request.Reason.Trim(),
            Source = string.IsNullOrWhiteSpace(request.Source) ? "manual" : request.Source.Trim(),
            StartedAtUtc = DateTime.UtcNow,
            EndsAtUtc = minutes is > 0 ? DateTime.UtcNow.AddMinutes(minutes.Value) : null,
            UntilChecklistDone = request.UntilChecklistDone,
            ManualOverrideUnlock = false
        };
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return await GetStatusAsync(userId, ct);
    }

    public async Task<PhoneLockStatusDto> ManualUnlockAsync(
        string userId,
        ManualUnlockRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var source = (request.Source ?? string.Empty).Trim().ToLowerInvariant();
        var isCoordinatorOverride = request.Override && source is "api" or "api_override" or "coordinator";
        var isPhysicalKey = !string.IsNullOrWhiteSpace(request.KeyToken)
            || source is "physical_key" or "nfc" or "qr";
        var isEmergencyPass = source == "emergency_pass";

        if (config.PhysicalKey.Enabled
            && config.PhysicalKey.RequireForUnlock
            && !isCoordinatorOverride
            && !isEmergencyPass)
        {
            if (isPhysicalKey)
            {
                await _wave2.EnsureKeyAllowedAsync(userId, config, request.KeyToken, "unlock", ct);
            }
            else if (!config.PhysicalKey.AllowEmergencyEscape)
            {
                throw new InvalidOperationException("Physical key required to unlock.");
            }
            else
            {
                // Bug-escape path: hold+code still allowed when AllowEmergencyEscape.
                var codeOk = string.IsNullOrEmpty(config.Emergency.Code)
                    || string.Equals(request.Code?.Trim(), config.Emergency.Code, StringComparison.Ordinal);
                if (!request.Override && !codeOk)
                    throw new InvalidOperationException("Physical key or emergency escape code required.");
            }
        }
        else if (!request.Override)
        {
            var codeOk = string.IsNullOrEmpty(config.Emergency.Code)
                || string.Equals(request.Code?.Trim(), config.Emergency.Code, StringComparison.Ordinal);
            if (!codeOk)
                throw new InvalidOperationException("Emergency code required to unlock.");
        }

        if (config.ActiveLock != null)
        {
            config.ActiveLock.Active = false;
            config.ActiveLock.ManualOverrideUnlock = true;
            config.ActiveLock.EndsAtUtc = DateTime.UtcNow;
            config.ActiveLock.UntilChecklistDone = false;
            config.ActiveLock.Reason = "Unlocked via " + (request.Source ?? "api");
        }
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return await GetStatusAsync(userId, ct);
    }

    public async Task<List<AllowlistEntryDto>> GetAllowlistAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        return config.Allowlist.Select(MapAllowlistDto).ToList();
    }

    public async Task<List<AllowlistEntryDto>> ReplaceAllowlistAsync(
        string userId,
        ReplaceAllowlistRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.Allowlist = MergeAllowlist(request.Packages ?? new());
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return config.Allowlist.Select(MapAllowlistDto).ToList();
    }

    public async Task<List<AllowlistEntryDto>> UpsertAllowlistAsync(
        string userId,
        UpsertAllowlistRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var pkg = request.PackageName.Trim();
        if (string.IsNullOrWhiteSpace(pkg))
            throw new ArgumentException("packageName is required");

        var existing = config.Allowlist.FirstOrDefault(a =>
            string.Equals(a.PackageName, pkg, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            if (!string.IsNullOrWhiteSpace(request.Label))
                existing.Label = request.Label.Trim();
        }
        else
        {
            config.Allowlist.Add(new PhoneLockAllowlistEntry
            {
                PackageName = pkg,
                Label = string.IsNullOrWhiteSpace(request.Label) ? pkg : request.Label.Trim(),
                Builtin = false
            });
        }

        EnsureAnchorNeverBlocked(config);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return config.Allowlist.Select(MapAllowlistDto).ToList();
    }

    public async Task<List<AllowlistEntryDto>> RemoveAllowlistAsync(
        string userId,
        string packageName,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var pkg = packageName.Trim();
        config.Allowlist = config.Allowlist
            .Where(a =>
            {
                if (!string.Equals(a.PackageName, pkg, StringComparison.OrdinalIgnoreCase))
                    return true;
                // Never remove Anchor / dialer / emergency builtins
                return a.Builtin && IsProtectedPackage(a.PackageName);
            })
            .ToList();
        EnsureAnchorNeverBlocked(config);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return config.Allowlist.Select(MapAllowlistDto).ToList();
    }

    public async Task<List<DailyAppCapDto>> GetCapsAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        return config.DailyCaps.Select(MapCapDto).ToList();
    }

    public async Task<DailyAppCapDto> UpsertCapAsync(
        string userId,
        UpsertDailyCapRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var pkg = request.PackageName.Trim();
        if (string.IsNullOrWhiteSpace(pkg))
            throw new ArgumentException("packageName is required");
        if (request.MinutesPerDay < 1)
            throw new ArgumentException("minutesPerDay must be >= 1");
        if (DeviceGuardMapper.IsBannedCapPackage(pkg, config.BannedInstall))
            throw new ArgumentException("Banned install packages cannot have a usage cap");

        var existing = config.DailyCaps.FirstOrDefault(c =>
            string.Equals(c.PackageName, pkg, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            existing = new DailyAppCap
            {
                Id = Guid.NewGuid().ToString("N"),
                PackageName = pkg
            };
            config.DailyCaps.Add(existing);
        }
        existing.MinutesPerDay = request.MinutesPerDay;
        if (!string.IsNullOrWhiteSpace(request.Label))
            existing.Label = request.Label.Trim();
        else if (string.IsNullOrWhiteSpace(existing.Label))
            existing.Label = pkg;

        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return MapCapDto(existing);
    }

    public async Task<List<DailyAppCapDto>> UpdateCapAsync(
        string userId,
        string id,
        UpsertDailyCapRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var existing = config.DailyCaps.FirstOrDefault(c => c.Id == id)
            ?? throw new KeyNotFoundException("Cap not found");
        if (!string.IsNullOrWhiteSpace(request.PackageName))
            existing.PackageName = request.PackageName.Trim();
        if (!string.IsNullOrWhiteSpace(request.Label))
            existing.Label = request.Label.Trim();
        if (request.MinutesPerDay >= 1)
            existing.MinutesPerDay = request.MinutesPerDay;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return config.DailyCaps.Select(MapCapDto).ToList();
    }

    public async Task<List<DailyAppCapDto>> DeleteCapAsync(string userId, string id, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.DailyCaps = config.DailyCaps.Where(c => c.Id != id).ToList();
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return config.DailyCaps.Select(MapCapDto).ToList();
    }

    public async Task<OnTrackCheckInDto> RecordOnTrackAsync(
        string userId,
        OnTrackAnswerRequest request,
        CancellationToken ct = default)
    {
        var answer = (request.Answer ?? string.Empty).Trim().ToLowerInvariant();
        if (answer is not ("yes" or "no" or "miss"))
            throw new ArgumentException("answer must be yes, no, or miss");

        var config = await EnsureConfigAsync(userId, ct);
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = localNow.ToString("yyyy-MM-dd");
        var promptId = string.IsNullOrWhiteSpace(request.PromptId)
            ? Guid.NewGuid().ToString("N")
            : request.PromptId.Trim();

        var existing = await _context.OnTrackCheckIns
            .Find(e => e.UserId == userId && e.PromptId == promptId)
            .FirstOrDefaultAsync(ct);

        var entry = existing ?? new OnTrackCheckIn
        {
            UserId = userId,
            PromptId = promptId,
            LocalDate = localDate,
            CreatedAt = DateTime.UtcNow
        };
        entry.Answer = answer;
        entry.ShownAtUtc = request.ShownAtUtc;
        entry.AnsweredAtUtc = DateTime.UtcNow;
        entry.UpdatedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.DeviceId))
            entry.DeviceId = request.DeviceId.Trim();
        if (!string.IsNullOrWhiteSpace(request.Platform))
            entry.Platform = request.Platform.Trim().ToLowerInvariant();

        var recent = await _context.OnTrackCheckIns
            .Find(e => e.UserId == userId && e.LocalDate == localDate)
            .SortByDescending(e => e.AnsweredAtUtc)
            .Limit(20)
            .ToListAsync(ct);

        // Include this answer when computing streak if new
        var streakAnswers = recent
            .Where(e => e.PromptId != promptId)
            .Select(e => e.Answer)
            .Prepend(answer)
            .ToList();
        var consecutive = 0;
        foreach (var a in streakAnswers)
        {
            if (a is "no" or "miss") consecutive++;
            else break;
        }

        var threshold = Math.Max(1, config.OnTrack.MissThreshold);
        var triggered = false;
        if (config.OnTrack.Enabled && consecutive >= threshold)
        {
            triggered = true;
            entry.TriggeredLock = true;
            config.ActiveLock = new ActiveLockState
            {
                Active = true,
                Reason = $"Off track ({consecutive} missed check-ins)",
                Source = "on_track_miss",
                StartedAtUtc = DateTime.UtcNow,
                EndsAtUtc = DateTime.UtcNow.AddMinutes(Math.Max(1, config.OnTrack.LockMinutesAfterMiss)),
                UntilChecklistDone = false,
                ManualOverrideUnlock = false
            };
            config.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        }

        if (existing == null)
            await _context.OnTrackCheckIns.InsertOneAsync(entry, cancellationToken: ct);
        else
            await _context.OnTrackCheckIns.ReplaceOneAsync(e => e.Id == entry.Id, entry, cancellationToken: ct);

        return MapCheckInDto(entry);
    }

    public async Task<List<OnTrackCheckInDto>> GetOnTrackLogAsync(
        string userId,
        string? localDate,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var date = localDate;
        if (string.IsNullOrWhiteSpace(date))
        {
            var tz = await ResolveTzAsync(config, userId, ct);
            date = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("yyyy-MM-dd");
        }

        var entries = await _context.OnTrackCheckIns
            .Find(e => e.UserId == userId && e.LocalDate == date)
            .SortByDescending(e => e.AnsweredAtUtc)
            .Limit(200)
            .ToListAsync(ct);
        return entries.Select(MapCheckInDto).ToList();
    }

    public async Task<OnTrackScoreDto> GetOnTrackScoreAsync(
        string userId,
        string? localDate,
        CancellationToken ct = default)
    {
        var log = await GetOnTrackLogAsync(userId, localDate, ct);
        var yes = log.Count(e => e.Answer == "yes");
        var no = log.Count(e => e.Answer == "no");
        var miss = log.Count(e => e.Answer == "miss");
        var total = log.Count;
        var score = total == 0 ? 100.0 : Math.Round(100.0 * yes / total, 1);
        var consecutive = 0;
        foreach (var e in log.OrderByDescending(x => x.AnsweredAtUtc))
        {
            if (e.Answer is "no" or "miss") consecutive++;
            else break;
        }

        return new OnTrackScoreDto
        {
            LocalDate = log.FirstOrDefault()?.LocalDate
                ?? localDate
                ?? string.Empty,
            YesCount = yes,
            NoCount = no,
            MissCount = miss,
            Total = total,
            ScorePercent = score,
            ConsecutiveMisses = consecutive
        };
    }

    public async Task<UsageVsCapDto> ReportUsageAsync(
        string userId,
        UsageReportRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var localDate = string.IsNullOrWhiteSpace(request.LocalDate)
            ? CapLocalDate(localNow, config.DailyCapResetTime)
            : request.LocalDate.Trim();

        var deviceId = (request.DeviceId ?? string.Empty).Trim();
        var platform = (request.Platform ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(platform) && string.IsNullOrEmpty(deviceId))
            platform = "android";

        var day = await _context.AppUsageDays
            .Find(d => d.UserId == userId && d.LocalDate == localDate && d.DeviceId == deviceId)
            .FirstOrDefaultAsync(ct);

        if (day == null)
        {
            day = new AppUsageDay
            {
                UserId = userId,
                LocalDate = localDate,
                DeviceId = deviceId,
                Platform = platform,
                CreatedAt = DateTime.UtcNow
            };
        }
        else if (!string.IsNullOrEmpty(platform))
        {
            day.Platform = platform;
        }

        var hasItems = request.Items is { Count: > 0 };
        var hasPackages = request.Packages is { Count: > 0 };

        if (hasItems)
        {
            // Desktop deltas: accumulate seconds → minutes for this device slice.
            var map = day.Packages
                .ToDictionary(p => p.PackageName, p => p, StringComparer.OrdinalIgnoreCase);
            foreach (var item in request.Items!)
            {
                if (string.IsNullOrWhiteSpace(item.Key) || item.Seconds <= 0) continue;
                var key = item.Key.Trim().ToLowerInvariant();
                if (!map.TryGetValue(key, out var row))
                {
                    row = new AppUsagePackage { PackageName = key };
                    map[key] = row;
                }

                row.UsedMinutes = Math.Max(0, row.UsedMinutes + item.Seconds / 60.0);
                if (!string.IsNullOrWhiteSpace(item.Category))
                    row.Category = item.Category.Trim().ToLowerInvariant();
            }

            day.Packages = map.Values.ToList();
        }
        else if (hasPackages)
        {
            // Phone (and legacy): replace cumulative minutes for this device slice.
            day.Packages = request.Packages!
                .Where(p => !string.IsNullOrWhiteSpace(p.PackageName))
                .Select(p => new AppUsagePackage
                {
                    PackageName = p.PackageName.Trim(),
                    UsedMinutes = Math.Max(0, p.UsedMinutes)
                })
                .ToList();
        }

        day.ReportedAtUtc = DateTime.UtcNow;
        day.UpdatedAt = DateTime.UtcNow;

        await _context.AppUsageDays.ReplaceOneAsync(
            d => d.UserId == userId && d.LocalDate == localDate && d.DeviceId == deviceId,
            day,
            new ReplaceOptions { IsUpsert = true },
            ct);

        var consequence = await _wave2.GetTodayConsequenceAsync(userId, config, ct);
        return await BuildUsageVsCapAsync(userId, config, localDate, consequence, ct);
    }

    public async Task<UsageVsCapDto> GetUsageAsync(
        string userId,
        string? localDate,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        var tz = await ResolveTzAsync(config, userId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var date = string.IsNullOrWhiteSpace(localDate)
            ? CapLocalDate(localNow, config.DailyCapResetTime)
            : localDate.Trim();
        var consequence = await _wave2.GetTodayConsequenceAsync(userId, config, ct);
        return await BuildUsageVsCapAsync(userId, config, date, consequence, ct);
    }

    private async Task<UsageVsCapDto> BuildUsageVsCapAsync(
        string userId,
        PhoneLockConfig config,
        string localDate,
        ConsequenceDto? consequence,
        CancellationToken ct)
    {
        // Aggregate usage across phone + desktop (and any other devices) for the day.
        var days = await _context.AppUsageDays
            .Find(d => d.UserId == userId && d.LocalDate == localDate)
            .ToListAsync(ct);

        var used = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var day in days)
        {
            foreach (var pkg in day.Packages ?? new())
            {
                if (string.IsNullOrWhiteSpace(pkg.PackageName)) continue;
                used.TryGetValue(pkg.PackageName, out var minutes);
                used[pkg.PackageName] = minutes + Math.Max(0, pkg.UsedMinutes);
            }
        }

        var apps = config.DailyCaps.Select(cap =>
        {
            used.TryGetValue(cap.PackageName, out var minutes);
            var effective = PhoneLockWave2Service.EffectiveCapMinutes(cap.MinutesPerDay, consequence);
            var remaining = Math.Max(0, effective - minutes);
            return new UsageCapRowDto
            {
                CapId = cap.Id,
                PackageName = cap.PackageName,
                Label = cap.Label,
                MinutesPerDay = effective,
                UsedMinutes = Math.Round(minutes, 1),
                RemainingMinutes = Math.Round(remaining, 1),
                CapHit = minutes >= effective
            };
        }).ToList();

        return new UsageVsCapDto
        {
            LocalDate = localDate,
            DailyCapResetTime = config.DailyCapResetTime,
            Apps = apps
        };
    }

    private async Task<PhoneLockConfig> EnsureConfigAsync(string userId, CancellationToken ct)
    {
        var existing = await _context.PhoneLockConfigs
            .Find(c => c.UserId == userId)
            .FirstOrDefaultAsync(ct);
        if (existing != null)
        {
            EnsureAnchorNeverBlocked(existing);
            EnsureWave2Defaults(existing);
            var changed = EnsureDeviceGuardDefaults(existing);
            if (EnsureUnificationDefaults(existing)) changed = true;
            if (StripBannedAppCaps(existing)) changed = true;
            if (changed)
            {
                existing.UpdatedAt = DateTime.UtcNow;
                await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == existing.Id, existing, cancellationToken: ct);
            }
            return existing;
        }

        var created = new PhoneLockConfig
        {
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Enabled = false,
            StrictMode = false,
            Allowlist = PhoneLockDefaults.DefaultAllowlist(),
            Bedtime = PhoneLockDefaults.DefaultBedtime(),
            MorningUntilChecklist = PhoneLockDefaults.DefaultMorning(),
            OnTrack = PhoneLockDefaults.DefaultOnTrack(),
            DailyCaps = new(),
            DailyCapResetTime = "04:00",
            Emergency = PhoneLockDefaults.DefaultEmergency(),
            PhysicalKey = PhoneLockDefaults.DefaultPhysicalKey(),
            CoolingOff = PhoneLockDefaults.DefaultCoolingOff(),
            EmergencyPass = PhoneLockDefaults.DefaultEmergencyPass(),
            MissionAlarm = PhoneLockDefaults.DefaultMissionAlarm(),
            FocusSession = PhoneLockDefaults.DefaultFocusSession(),
            Friction = PhoneLockDefaults.DefaultFriction(),
            HabitPrice = PhoneLockDefaults.DefaultHabitPrice(),
            WindDown = PhoneLockDefaults.DefaultWindDown(),
            BannedInstall = DeviceGuardMapper.DefaultBannedInstall(),
            AdultBlock = DeviceGuardMapper.DefaultAdultBlock(),
            PrivateDns = DeviceGuardMapper.DefaultPrivateDns(),
            OverrideExit = DeviceGuardMapper.DefaultOverrideExit(),
            ProblematicApps = DeviceGuardMapper.DefaultProblematicApps(),
            Timezone = "Europe/Athens"
        };
        await _context.PhoneLockConfigs.InsertOneAsync(created, cancellationToken: ct);
        _logger.LogInformation("Seeded disabled phone lock config for {UserId}", userId);
        return created;
    }

    private void MaybeApplySchedules(
        PhoneLockConfig config,
        DateTime localNow,
        int checklistRemaining,
        ConsequenceDto? consequence)
    {
        var minutes = localNow.Hour * 60 + localNow.Minute;
        var day = (int)localNow.DayOfWeek;
        var bedtimeStart = PhoneLockWave2Service.EffectiveBedtimeStart(config, consequence);

        var inBedtime = config.Bedtime.Enabled
            && InWindow(minutes, bedtimeStart, config.Bedtime.EndMinutes)
            && (config.Bedtime.ActiveDays.Count == 0 || config.Bedtime.ActiveDays.Contains(day));
        var inMorning = config.MorningUntilChecklist.Enabled
            && InWindow(minutes, config.MorningUntilChecklist.StartMinutes, config.MorningUntilChecklist.EndMinutes)
            && checklistRemaining > 0;

        // Emergency / API unlock suppresses schedule re-lock until the window ends.
        if (config.ActiveLock?.ManualOverrideUnlock == true && !config.ActiveLock.Active)
        {
            if (!inBedtime && !inMorning)
            {
                config.ActiveLock.ManualOverrideUnlock = false;
            }
            else
            {
                return;
            }
        }

        if (config.ActiveLock?.Active == true
            && config.ActiveLock.Source is "manual" or "on_track_miss" or "api" or "focus_session" or "focus_fail" or "pickup_cap")
        {
            return;
        }

        if (inBedtime)
        {
            config.ActiveLock = new ActiveLockState
            {
                Active = true,
                Reason = "Bedtime lock",
                Source = "bedtime",
                StartedAtUtc = DateTime.UtcNow,
                EndsAtUtc = null,
                UntilChecklistDone = false
            };
            return;
        }

        if (inMorning)
        {
            config.ActiveLock = new ActiveLockState
            {
                Active = true,
                Reason = "Morning lock — finish checklist",
                Source = "morning_checklist",
                StartedAtUtc = DateTime.UtcNow,
                EndsAtUtc = null,
                UntilChecklistDone = true
            };
            return;
        }

        if (config.ActiveLock?.Active == true
            && config.ActiveLock.Source is "bedtime" or "morning_checklist")
        {
            config.ActiveLock.Active = false;
            config.ActiveLock.EndsAtUtc = DateTime.UtcNow;
        }
    }

    private static void RefreshActiveLock(PhoneLockConfig config, int checklistRemaining)
    {
        var lockState = config.ActiveLock;
        if (lockState == null || !lockState.Active) return;

        if (lockState.EndsAtUtc.HasValue && lockState.EndsAtUtc.Value <= DateTime.UtcNow)
        {
            lockState.Active = false;
            return;
        }

        if (lockState.UntilChecklistDone && checklistRemaining <= 0)
        {
            lockState.Active = false;
            lockState.EndsAtUtc = DateTime.UtcNow;
        }
    }

    private static bool IsLockEffectivelyActive(PhoneLockConfig config, int checklistRemaining)
    {
        if (!config.Enabled) return false;
        var lockState = config.ActiveLock;
        if (lockState == null || !lockState.Active) return false;
        if (lockState.ManualOverrideUnlock && !lockState.Active) return false;
        if (lockState.EndsAtUtc.HasValue && lockState.EndsAtUtc.Value <= DateTime.UtcNow) return false;
        if (lockState.UntilChecklistDone && checklistRemaining <= 0) return false;
        return true;
    }

    private static int? RemainingSeconds(ActiveLockState? lockState)
    {
        if (lockState?.Active != true || !lockState.EndsAtUtc.HasValue) return null;
        var secs = (int)Math.Ceiling((lockState.EndsAtUtc.Value - DateTime.UtcNow).TotalSeconds);
        return Math.Max(0, secs);
    }

    private async Task<(int Remaining, List<string> Titles)> GetChecklistAsync(
        string userId,
        DateTime localDate,
        CancellationToken ct)
    {
        var items = await _context.BetterItems
            .Find(b => b.UserId == userId && b.Date == localDate && !b.Completed)
            .Limit(20)
            .ToListAsync(ct);
        return (items.Count, items.Select(i => i.Title).Where(t => !string.IsNullOrWhiteSpace(t)).ToList());
    }

    private async Task<TimeZoneInfo> ResolveTzAsync(PhoneLockConfig config, string userId, CancellationToken ct)
    {
        var id = string.IsNullOrWhiteSpace(config.Timezone) ? "Europe/Athens" : config.Timezone;
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
            return tz;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch
        {
            return await _dayClock.GetTimeZoneInfoAsync(userId, ct);
        }
    }

    /// <summary>
    /// Cap day rolls at reset time (default 04:00). Before reset, localDate is yesterday.
    /// </summary>
    public static string CapLocalDate(DateTime localNow, string resetTime)
    {
        var resetMinutes = ParseHhMm(resetTime, 4 * 60);
        var minutes = localNow.Hour * 60 + localNow.Minute;
        var date = localNow.Date;
        if (minutes < resetMinutes)
            date = date.AddDays(-1);
        return date.ToString("yyyy-MM-dd");
    }

    public static int ParseHhMm(string? value, int fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var parts = value.Split(':');
        if (parts.Length < 2) return fallback;
        if (!int.TryParse(parts[0], out var h) || !int.TryParse(parts[1], out var m)) return fallback;
        return Math.Clamp(h, 0, 23) * 60 + Math.Clamp(m, 0, 59);
    }

    public static bool InWindow(int nowMinutes, int start, int end)
    {
        if (start == end) return true;
        if (start < end) return nowMinutes >= start && nowMinutes < end;
        return nowMinutes >= start || nowMinutes < end;
    }

    private static List<PhoneLockAllowlistEntry> MergeAllowlist(List<AllowlistEntryDto> incoming)
    {
        var map = new Dictionary<string, PhoneLockAllowlistEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var builtin in PhoneLockDefaults.DefaultAllowlist())
            map[builtin.PackageName] = builtin;
        foreach (var entry in incoming)
        {
            if (string.IsNullOrWhiteSpace(entry.PackageName)) continue;
            var pkg = entry.PackageName.Trim();
            if (map.TryGetValue(pkg, out var existing) && existing.Builtin)
            {
                if (!string.IsNullOrWhiteSpace(entry.Label))
                    existing.Label = entry.Label.Trim();
                continue;
            }
            map[pkg] = new PhoneLockAllowlistEntry
            {
                PackageName = pkg,
                Label = string.IsNullOrWhiteSpace(entry.Label) ? pkg : entry.Label.Trim(),
                Builtin = IsProtectedPackage(pkg)
            };
        }
        return map.Values.ToList();
    }

    private static void EnsureAnchorNeverBlocked(PhoneLockConfig config)
    {
        foreach (var builtin in PhoneLockDefaults.DefaultAllowlist().Where(b => IsProtectedPackage(b.PackageName)))
        {
            if (config.Allowlist.All(a => !string.Equals(a.PackageName, builtin.PackageName, StringComparison.OrdinalIgnoreCase)))
                config.Allowlist.Add(builtin);
        }
    }

    private static void EnsureWave2Defaults(PhoneLockConfig config)
    {
        config.PhysicalKey ??= PhoneLockDefaults.DefaultPhysicalKey();
        config.CoolingOff ??= PhoneLockDefaults.DefaultCoolingOff();
        config.EmergencyPass ??= PhoneLockDefaults.DefaultEmergencyPass();
        config.MissionAlarm ??= PhoneLockDefaults.DefaultMissionAlarm();
        config.FocusSession ??= PhoneLockDefaults.DefaultFocusSession();
        config.Friction ??= PhoneLockDefaults.DefaultFriction();
        config.HabitPrice ??= PhoneLockDefaults.DefaultHabitPrice();
        config.WindDown ??= PhoneLockDefaults.DefaultWindDown();
        config.Friction.FrictionPackages ??= new();
    }

    internal static bool EnsureDeviceGuardDefaults(PhoneLockConfig config)
    {
        var changed = false;
        if (config.BannedInstall == null)
        {
            config.BannedInstall = DeviceGuardMapper.DefaultBannedInstall();
            changed = true;
        }
        else
        {
            config.BannedInstall.Packages ??= new();
        }

        if (config.AdultBlock == null)
        {
            config.AdultBlock = DeviceGuardMapper.DefaultAdultBlock();
            changed = true;
        }
        else
        {
            config.AdultBlock.Domains ??= new();
            config.AdultBlock.Keywords ??= new();
            config.AdultBlock.BrowserPackages ??= new();
            if (config.AdultBlock.Domains.Count == 0)
            {
                config.AdultBlock.Domains = DeviceGuardDefaults.DefaultAdultDomains();
                changed = true;
            }
            if (config.AdultBlock.Keywords.Count == 0)
            {
                config.AdultBlock.Keywords = DeviceGuardDefaults.DefaultAdultKeywords();
                changed = true;
            }
            if (config.AdultBlock.BrowserPackages.Count == 0)
            {
                config.AdultBlock.BrowserPackages = DeviceGuardDefaults.DefaultBrowserPackages();
                changed = true;
            }
        }

        if (config.ProblematicApps == null)
        {
            config.ProblematicApps = DeviceGuardMapper.DefaultProblematicApps();
            changed = true;
        }
        else
        {
            config.ProblematicApps.Packages ??= new();
        }

        return changed;
    }

    internal static bool EnsureUnificationDefaults(PhoneLockConfig config)
    {
        var changed = false;
        if (config.PrivateDns == null)
        {
            config.PrivateDns = DeviceGuardMapper.DefaultPrivateDns();
            changed = true;
        }
        else if (string.IsNullOrWhiteSpace(config.PrivateDns.Hostname))
        {
            config.PrivateDns.Hostname = DeviceGuardDefaults.DefaultPrivateDnsHostname;
            changed = true;
        }

        if (config.OverrideExit == null)
        {
            config.OverrideExit = DeviceGuardMapper.DefaultOverrideExit();
            changed = true;
        }
        return changed;
    }

    internal static bool StripBannedAppCaps(PhoneLockConfig config)
    {
        var before = config.DailyCaps?.Count ?? 0;
        config.DailyCaps = (config.DailyCaps ?? new())
            .Where(c => !DeviceGuardMapper.IsBannedCapPackage(c.PackageName, config.BannedInstall))
            .ToList();
        return config.DailyCaps.Count != before;
    }

    private static bool IsProtectedPackage(string packageName)
    {
        var p = packageName.ToLowerInvariant();
        return p is "com.pos.mobile"
            or "com.google.android.dialer"
            or "com.samsung.android.dialer"
            or "com.android.dialer"
            or "com.android.phone"
            or "com.android.server.telecom"
            or "com.android.incallui"
            or "com.android.emergency"
            or "com.android.systemui"
            || p.Contains("dialer")
            || p.Contains("emergency");
    }

    private async Task<PhoneLockConfigDto> ToDtoAsync(PhoneLockConfig config, string userId, CancellationToken ct)
    {
        var pending = await _wave2.ListPendingAsync(userId, ct);
        var consequence = await _wave2.GetTodayConsequenceAsync(userId, config, ct);
        return new PhoneLockConfigDto
        {
            Id = config.Id,
            Enabled = config.Enabled,
            StrictMode = config.StrictMode,
            Timezone = config.Timezone,
            Allowlist = config.Allowlist.Select(MapAllowlistDto).ToList(),
            Bedtime = new ScheduleWindowDto
            {
                Enabled = config.Bedtime.Enabled,
                StartMinutes = config.Bedtime.StartMinutes,
                EndMinutes = config.Bedtime.EndMinutes,
                ActiveDays = config.Bedtime.ActiveDays
            },
            MorningUntilChecklist = new ToggleScheduleDto
            {
                Enabled = config.MorningUntilChecklist.Enabled,
                StartMinutes = config.MorningUntilChecklist.StartMinutes,
                EndMinutes = config.MorningUntilChecklist.EndMinutes
            },
            OnTrack = MapOnTrackDto(config.OnTrack),
            DailyCaps = config.DailyCaps.Select(MapCapDto).ToList(),
            DailyCapResetTime = config.DailyCapResetTime,
            Emergency = new EmergencyEscapeDto
            {
                HoldSeconds = config.Emergency.HoldSeconds,
                Code = config.Emergency.Code
            },
            PhysicalKey = PhoneLockConfigMapper.MapPhysicalKey(config.PhysicalKey),
            CoolingOff = PhoneLockConfigMapper.MapCoolingOff(config.CoolingOff),
            EmergencyPass = PhoneLockConfigMapper.MapEmergencyPass(config.EmergencyPass),
            MissionAlarm = PhoneLockConfigMapper.MapMissionAlarm(config.MissionAlarm),
            FocusSession = PhoneLockConfigMapper.MapFocusSession(config.FocusSession),
            Friction = PhoneLockConfigMapper.MapFriction(config.Friction),
            HabitPrice = PhoneLockConfigMapper.MapHabitPrice(config.HabitPrice),
            WindDown = PhoneLockConfigMapper.MapWindDown(config.WindDown),
            ActiveLock = config.ActiveLock == null ? null : new ActiveLockDto
            {
                Active = config.ActiveLock.Active,
                Reason = config.ActiveLock.Reason,
                Source = config.ActiveLock.Source,
                StartedAtUtc = config.ActiveLock.StartedAtUtc,
                EndsAtUtc = config.ActiveLock.EndsAtUtc,
                UntilChecklistDone = config.ActiveLock.UntilChecklistDone,
                ManualOverrideUnlock = config.ActiveLock.ManualOverrideUnlock,
                RemainingSeconds = RemainingSeconds(config.ActiveLock)
            },
            ActiveFocus = config.ActiveFocus == null ? null : PhoneLockWave2Service.MapFocus(config.ActiveFocus),
            Pending = pending,
            TodayConsequence = consequence,
            BannedInstall = DeviceGuardMapper.MapBanned(config.BannedInstall),
            AdultBlock = DeviceGuardMapper.MapAdult(config.AdultBlock),
            PrivateDns = DeviceGuardMapper.MapPrivateDns(config.PrivateDns),
            OverrideExit = DeviceGuardMapper.MapOverrideExit(config.OverrideExit),
            ProblematicApps = DeviceGuardMapper.MapProblematic(config.ProblematicApps)
        };
    }

    // Wave-2 surface for controller
    public PhoneLockWave2Service Wave2 => _wave2;

    public Task<PhoneLockConfig> EnsureConfigPublicAsync(string userId, CancellationToken ct = default)
        => EnsureConfigAsync(userId, ct);

    private static AllowlistEntryDto MapAllowlistDto(PhoneLockAllowlistEntry e) => new()
    {
        PackageName = e.PackageName,
        Label = e.Label,
        Builtin = e.Builtin
    };

    private static OnTrackSettingsDto MapOnTrackDto(OnTrackSettings s) => new()
    {
        Enabled = s.Enabled,
        StartMinutes = s.StartMinutes,
        EndMinutes = s.EndMinutes,
        ActiveDays = s.ActiveDays,
        IntervalMinutes = s.IntervalMinutes,
        MissThreshold = s.MissThreshold,
        LockMinutesAfterMiss = s.LockMinutesAfterMiss,
        MissAfterSeconds = s.MissAfterSeconds
    };

    private static OnTrackSettings MapOnTrack(OnTrackSettingsDto d) => new()
    {
        Enabled = d.Enabled,
        StartMinutes = d.StartMinutes,
        EndMinutes = d.EndMinutes,
        ActiveDays = d.ActiveDays ?? new(),
        IntervalMinutes = Math.Max(1, d.IntervalMinutes),
        MissThreshold = Math.Max(1, d.MissThreshold),
        LockMinutesAfterMiss = Math.Max(1, d.LockMinutesAfterMiss),
        MissAfterSeconds = Math.Max(15, d.MissAfterSeconds)
    };

    private static PhoneLockScheduleWindow MapWindow(ScheduleWindowDto d) => new()
    {
        Enabled = d.Enabled,
        StartMinutes = d.StartMinutes,
        EndMinutes = d.EndMinutes,
        ActiveDays = d.ActiveDays ?? new()
    };

    private static DailyAppCap MapCap(DailyAppCapDto d) => new()
    {
        Id = string.IsNullOrWhiteSpace(d.Id) ? Guid.NewGuid().ToString("N") : d.Id,
        PackageName = d.PackageName,
        Label = d.Label,
        MinutesPerDay = d.MinutesPerDay
    };

    private static DailyAppCapDto MapCapDto(DailyAppCap c) => new()
    {
        Id = c.Id,
        PackageName = c.PackageName,
        Label = c.Label,
        MinutesPerDay = c.MinutesPerDay
    };

    private static OnTrackCheckInDto MapCheckInDto(OnTrackCheckIn e) => new()
    {
        Id = e.Id,
        LocalDate = e.LocalDate,
        PromptId = e.PromptId,
        Answer = e.Answer,
        ShownAtUtc = e.ShownAtUtc,
        AnsweredAtUtc = e.AnsweredAtUtc,
        TriggeredLock = e.TriggeredLock,
        DeviceId = e.DeviceId,
        Platform = e.Platform
    };

    public async Task<DeviceGuardDto> GetGuardAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        return new DeviceGuardDto
        {
            BannedInstall = DeviceGuardMapper.MapBanned(config.BannedInstall),
            AdultBlock = DeviceGuardMapper.MapAdult(config.AdultBlock),
            PrivateDns = DeviceGuardMapper.MapPrivateDns(config.PrivateDns),
            OverrideExit = DeviceGuardMapper.MapOverrideExit(config.OverrideExit),
            ProblematicApps = DeviceGuardMapper.MapProblematic(config.ProblematicApps)
        };
    }

    public async Task<ProblematicAppsDto> UpdateProblematicAppsAsync(
        string userId,
        UpdateProblematicAppsRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.ProblematicApps ??= DeviceGuardMapper.DefaultProblematicApps();
        if (request.Enabled.HasValue) config.ProblematicApps.Enabled = request.Enabled.Value;
        if (request.Packages != null)
        {
            config.ProblematicApps.Packages = request.Packages
                .Select(ToProblematicPackage)
                .Where(p => !string.IsNullOrWhiteSpace(p.PackageName))
                .GroupBy(p => p.PackageName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapProblematic(config.ProblematicApps);
    }

    public async Task<ProblematicAppsDto> UpsertProblematicAppAsync(
        string userId,
        UpsertProblematicAppRequest request,
        CancellationToken ct = default)
    {
        var pkg = DeviceGuardMapper.NormalizePackage(request.PackageName);
        if (string.IsNullOrWhiteSpace(pkg))
            throw new ArgumentException("packageName is required");

        var config = await EnsureConfigAsync(userId, ct);
        config.ProblematicApps ??= DeviceGuardMapper.DefaultProblematicApps();
        config.ProblematicApps.Packages ??= new();
        var existing = config.ProblematicApps.Packages.FirstOrDefault(p =>
            string.Equals(p.PackageName, pkg, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            config.ProblematicApps.Packages.Add(new ProblematicAppPackage
            {
                PackageName = pkg,
                Label = string.IsNullOrWhiteSpace(request.Label) ? pkg : request.Label.Trim(),
                Aliases = DeviceGuardMapper.NormalizeList(request.Aliases),
                Enabled = request.Enabled ?? true,
                Builtin = false
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(request.Label)) existing.Label = request.Label.Trim();
            if (request.Aliases != null) existing.Aliases = DeviceGuardMapper.NormalizeList(request.Aliases);
            if (request.Enabled.HasValue) existing.Enabled = request.Enabled.Value;
        }
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapProblematic(config.ProblematicApps);
    }

    public async Task<ProblematicAppsDto> RemoveProblematicAppAsync(
        string userId,
        string packageName,
        CancellationToken ct = default)
    {
        var pkg = DeviceGuardMapper.NormalizePackage(packageName);
        var config = await EnsureConfigAsync(userId, ct);
        config.ProblematicApps ??= DeviceGuardMapper.DefaultProblematicApps();
        config.ProblematicApps.Packages = (config.ProblematicApps.Packages ?? new())
            .Where(p => !string.Equals(p.PackageName, pkg, StringComparison.OrdinalIgnoreCase)
                        && !(p.Aliases ?? new()).Any(a => string.Equals(a, pkg, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapProblematic(config.ProblematicApps);
    }

    public async Task<BannedInstallDto> UpdateBannedInstallAsync(
        string userId,
        UpdateBannedInstallRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.BannedInstall ??= DeviceGuardMapper.DefaultBannedInstall();
        var next = CloneBanned(config.BannedInstall);
        if (request.Enabled.HasValue) next.Enabled = request.Enabled.Value;
        if (request.AutoRemove.HasValue) next.AutoRemove = request.AutoRemove.Value;
        if (request.Packages != null)
        {
            next.Packages = request.Packages
                .Select(ToBannedPackage)
                .Where(p => !string.IsNullOrWhiteSpace(p.PackageName))
                .GroupBy(p => p.PackageName, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }
        var nextDto = DeviceGuardMapper.MapBanned(next);
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { BannedInstall = nextDto }, "bannedInstall.loosen", IsBannedLooser(config.BannedInstall, nextDto), ct))
            return DeviceGuardMapper.MapBanned(config.BannedInstall);
        config.BannedInstall = next;
        StripBannedAppCaps(config);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapBanned(config.BannedInstall);
    }

    public async Task<BannedInstallDto> UpsertBannedPackageAsync(
        string userId,
        UpsertBannedPackageRequest request,
        CancellationToken ct = default)
    {
        var pkg = DeviceGuardMapper.NormalizePackage(request.PackageName);
        if (string.IsNullOrWhiteSpace(pkg))
            throw new ArgumentException("packageName is required");

        var config = await EnsureConfigAsync(userId, ct);
        config.BannedInstall ??= DeviceGuardMapper.DefaultBannedInstall();
        config.BannedInstall.Packages ??= new();
        var existing = config.BannedInstall.Packages.FirstOrDefault(p =>
            string.Equals(p.PackageName, pkg, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            config.BannedInstall.Packages.Add(new BannedInstallPackage
            {
                PackageName = pkg,
                Label = string.IsNullOrWhiteSpace(request.Label) ? pkg : request.Label.Trim(),
                Aliases = DeviceGuardMapper.NormalizeList(request.Aliases),
                PlaySearchTerms = (request.PlaySearchTerms ?? new()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList(),
                Enabled = request.Enabled ?? true,
                Builtin = false
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(request.Label)) existing.Label = request.Label.Trim();
            if (request.Aliases != null) existing.Aliases = DeviceGuardMapper.NormalizeList(request.Aliases);
            if (request.PlaySearchTerms != null)
                existing.PlaySearchTerms = request.PlaySearchTerms.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            if (request.Enabled.HasValue) existing.Enabled = request.Enabled.Value;
        }
        var loosening = existing != null && request.Enabled == false;
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { BannedInstall = DeviceGuardMapper.MapBanned(config.BannedInstall) }, "bannedInstall.loosen", loosening, ct))
        {
            // Reload would still have the queued package; return current without the disable.
            var fresh = await EnsureConfigAsync(userId, ct);
            return DeviceGuardMapper.MapBanned(fresh.BannedInstall);
        }
        config.UpdatedAt = DateTime.UtcNow;
        StripBannedAppCaps(config);
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapBanned(config.BannedInstall);
    }

    public async Task<BannedInstallDto> RemoveBannedPackageAsync(
        string userId,
        string packageName,
        CancellationToken ct = default)
    {
        var pkg = DeviceGuardMapper.NormalizePackage(packageName);
        var config = await EnsureConfigAsync(userId, ct);
        config.BannedInstall ??= DeviceGuardMapper.DefaultBannedInstall();
        var remaining = (config.BannedInstall.Packages ?? new())
            .Where(p => !string.Equals(p.PackageName, pkg, StringComparison.OrdinalIgnoreCase)
                        && !(p.Aliases ?? new()).Any(a => string.Equals(a, pkg, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var nextDto = DeviceGuardMapper.MapBanned(new BannedInstallSettings
        {
            Enabled = config.BannedInstall.Enabled,
            AutoRemove = config.BannedInstall.AutoRemove,
            Packages = remaining
        });
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { BannedInstall = nextDto }, "bannedInstall.loosen", true, ct))
            return DeviceGuardMapper.MapBanned(config.BannedInstall);
        config.BannedInstall.Packages = remaining;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapBanned(config.BannedInstall);
    }

    public async Task<AdultBlockDto> UpdateAdultBlockAsync(
        string userId,
        UpdateAdultBlockRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.AdultBlock ??= DeviceGuardMapper.DefaultAdultBlock();
        var next = new AdultBlockSettings
        {
            Enabled = request.Enabled ?? config.AdultBlock.Enabled,
            Domains = request.Domains != null
                ? request.Domains.Select(DeviceGuardMapper.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToList()
                : (config.AdultBlock.Domains ?? new()).ToList(),
            Keywords = request.Keywords != null
                ? DeviceGuardMapper.NormalizeList(request.Keywords)
                : (config.AdultBlock.Keywords ?? new()).ToList(),
            BrowserPackages = request.BrowserPackages != null
                ? DeviceGuardMapper.NormalizeList(request.BrowserPackages)
                : (config.AdultBlock.BrowserPackages ?? new()).ToList()
        };
        var nextDto = DeviceGuardMapper.MapAdult(next);
        var looser = (config.AdultBlock.Enabled && !next.Enabled)
            || (config.AdultBlock.Domains ?? new()).Any(d => !(next.Domains ?? new()).Contains(d, StringComparer.OrdinalIgnoreCase))
            || (config.AdultBlock.Keywords ?? new()).Any(k => !(next.Keywords ?? new()).Contains(k, StringComparer.OrdinalIgnoreCase));
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { AdultBlock = nextDto }, "adultBlock.loosen", looser, ct))
            return DeviceGuardMapper.MapAdult(config.AdultBlock);
        config.AdultBlock = next;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapAdult(config.AdultBlock);
    }

    public async Task<AdultBlockDto> AddAdultDomainAsync(string userId, string value, CancellationToken ct = default)
    {
        var domain = DeviceGuardMapper.NormalizeDomain(value);
        if (string.IsNullOrWhiteSpace(domain)) throw new ArgumentException("domain is required");
        var config = await EnsureConfigAsync(userId, ct);
        config.AdultBlock ??= DeviceGuardMapper.DefaultAdultBlock();
        config.AdultBlock.Domains ??= new();
        if (!config.AdultBlock.Domains.Any(d => string.Equals(d, domain, StringComparison.OrdinalIgnoreCase)))
            config.AdultBlock.Domains.Add(domain);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapAdult(config.AdultBlock);
    }

    public async Task<AdultBlockDto> RemoveAdultDomainAsync(string userId, string value, CancellationToken ct = default)
    {
        var domain = DeviceGuardMapper.NormalizeDomain(value);
        var config = await EnsureConfigAsync(userId, ct);
        config.AdultBlock ??= DeviceGuardMapper.DefaultAdultBlock();
        var remaining = (config.AdultBlock.Domains ?? new())
            .Where(d => !string.Equals(DeviceGuardMapper.NormalizeDomain(d), domain, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var nextDto = DeviceGuardMapper.MapAdult(config.AdultBlock);
        nextDto.Domains = remaining;
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { AdultBlock = nextDto }, "adultBlock.loosen", remaining.Count < (config.AdultBlock.Domains ?? new()).Count, ct))
            return DeviceGuardMapper.MapAdult(config.AdultBlock);
        config.AdultBlock.Domains = remaining;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapAdult(config.AdultBlock);
    }

    public async Task<AdultBlockDto> AddAdultKeywordAsync(string userId, string value, CancellationToken ct = default)
    {
        var keyword = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(keyword)) throw new ArgumentException("keyword is required");
        var config = await EnsureConfigAsync(userId, ct);
        config.AdultBlock ??= DeviceGuardMapper.DefaultAdultBlock();
        config.AdultBlock.Keywords ??= new();
        if (!config.AdultBlock.Keywords.Any(k => string.Equals(k, keyword, StringComparison.OrdinalIgnoreCase)))
            config.AdultBlock.Keywords.Add(keyword);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapAdult(config.AdultBlock);
    }

    public async Task<AdultBlockDto> RemoveAdultKeywordAsync(string userId, string value, CancellationToken ct = default)
    {
        var keyword = (value ?? string.Empty).Trim().ToLowerInvariant();
        var config = await EnsureConfigAsync(userId, ct);
        config.AdultBlock ??= DeviceGuardMapper.DefaultAdultBlock();
        var remaining = (config.AdultBlock.Keywords ?? new())
            .Where(k => !string.Equals(k, keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var nextDto = DeviceGuardMapper.MapAdult(config.AdultBlock);
        nextDto.Keywords = remaining;
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { AdultBlock = nextDto }, "adultBlock.loosen", remaining.Count < (config.AdultBlock.Keywords ?? new()).Count, ct))
            return DeviceGuardMapper.MapAdult(config.AdultBlock);
        config.AdultBlock.Keywords = remaining;
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapAdult(config.AdultBlock);
    }

    public async Task<PrivateDnsSettingsDto> UpdatePrivateDnsAsync(
        string userId,
        UpdatePrivateDnsRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.PrivateDns ??= DeviceGuardMapper.DefaultPrivateDns();
        var next = DeviceGuardMapper.MapPrivateDns(config.PrivateDns);
        if (request.Enabled.HasValue) next.Enabled = request.Enabled.Value;
        if (!string.IsNullOrWhiteSpace(request.Hostname)) next.Hostname = request.Hostname.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(request.Provider)) next.Provider = request.Provider.Trim().ToLowerInvariant();
        var looser = (config.PrivateDns.Enabled && !next.Enabled)
            || !string.Equals(config.PrivateDns.Hostname, next.Hostname, StringComparison.OrdinalIgnoreCase);
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { PrivateDns = next }, "privateDns.loosen", looser, ct))
            return DeviceGuardMapper.MapPrivateDns(config.PrivateDns);
        config.PrivateDns = DeviceGuardMapper.FromPrivateDnsDto(next);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapPrivateDns(config.PrivateDns);
    }

    public async Task<OverrideExitSettingsDto> UpdateOverrideExitAsync(
        string userId,
        UpdateOverrideExitRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.OverrideExit ??= DeviceGuardMapper.DefaultOverrideExit();
        var next = DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
        if (request.Enabled.HasValue) next.Enabled = request.Enabled.Value;
        if (request.ChordHoldMs.HasValue) next.ChordHoldMs = request.ChordHoldMs.Value;
        if (request.HiddenHoldMs.HasValue) next.HiddenHoldMs = request.HiddenHoldMs.Value;
        if (request.CountdownSeconds.HasValue) next.CountdownSeconds = request.CountdownSeconds.Value;
        if (!string.IsNullOrWhiteSpace(request.PausePhrase)) next.PausePhrase = request.PausePhrase.Trim();
        if (!string.IsNullOrWhiteSpace(request.ReleasePhrase)) next.ReleasePhrase = request.ReleasePhrase.Trim();
        if (request.TempPauseMinutes.HasValue) next.TempPauseMinutes = request.TempPauseMinutes.Value;
        if (request.MaxPausesPerDay.HasValue) next.MaxPausesPerDay = request.MaxPausesPerDay.Value;
        if (request.PermanentCoolingHours.HasValue) next.PermanentCoolingHours = request.PermanentCoolingHours.Value;
        var current = DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
        var looser = (current.Enabled && !next.Enabled)
            || next.CountdownSeconds < current.CountdownSeconds
            || next.TempPauseMinutes > current.TempPauseMinutes
            || next.MaxPausesPerDay > current.MaxPausesPerDay
            || next.PermanentCoolingHours < current.PermanentCoolingHours
            || !string.Equals(current.PausePhrase, next.PausePhrase, StringComparison.Ordinal)
            || !string.Equals(current.ReleasePhrase, next.ReleasePhrase, StringComparison.Ordinal);
        if (await TryQueueGuardLoosenAsync(userId, config, new UpdatePhoneLockConfigRequest { OverrideExit = next }, "overrideExit.loosen", looser, ct))
            return DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
        config.OverrideExit = DeviceGuardMapper.FromOverrideExitDto(next);
        config.UpdatedAt = DateTime.UtcNow;
        await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
        return DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
    }

    public async Task<PhoneLockOverrideStatusDto> GetOverrideStatusAsync(string userId, CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        await ApplyDuePermanentReleaseAsync(userId, config, ct);
        var localDate = CapLocalDate(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, await ResolveTzAsync(config, userId, ct)), config.DailyCapResetTime);
        var pauses = await CountPausesTodayAsync(userId, localDate, ct);
        var pauseUntil = await GetOverridePauseUntilAsync(userId, ct);
        var pending = await GetPendingPermanentAsync(userId, ct);
        var settings = DeviceGuardMapper.MapOverrideExit(config.OverrideExit);
        return new PhoneLockOverrideStatusDto
        {
            PauseActive = pauseUntil.HasValue && pauseUntil.Value > DateTime.UtcNow,
            PauseUntilUtc = pauseUntil,
            PausesUsedToday = pauses,
            MaxPausesPerDay = settings.MaxPausesPerDay,
            PermanentPending = pending != null,
            PermanentAppliesAtUtc = pending?.AppliesAtUtc,
            Settings = settings
        };
    }

    public async Task<List<PhoneLockOverrideDto>> ListOverridesAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _context.PhoneLockOverrideLogs
            .Find(r => r.UserId == userId)
            .SortByDescending(r => r.AtUtc)
            .Limit(100)
            .ToListAsync(ct);
        return rows.Select(MapOverride).ToList();
    }

    public async Task<PhoneLockOverrideStatusDto> RecordOverrideAsync(
        string userId,
        PhoneLockOverrideRequest request,
        CancellationToken ct = default)
    {
        var config = await EnsureConfigAsync(userId, ct);
        config.OverrideExit ??= DeviceGuardMapper.DefaultOverrideExit();
        if (!config.OverrideExit.Enabled)
            throw new InvalidOperationException("Emergency override is disabled");

        var kind = (request.Kind ?? "pause").Trim().ToLowerInvariant();
        var settings = config.OverrideExit;
        var phrase = (request.Phrase ?? string.Empty).Trim();
        var tz = await ResolveTzAsync(config, userId, ct);
        var localDate = CapLocalDate(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz), config.DailyCapResetTime);

        if (kind == "pause")
        {
            if (!string.Equals(phrase, settings.PausePhrase, StringComparison.Ordinal))
                throw new InvalidOperationException("Pause phrase did not match");
            var used = await CountPausesTodayAsync(userId, localDate, ct);
            if (used >= settings.MaxPausesPerDay)
                throw new InvalidOperationException("Daily pause already used");
            var until = DateTime.UtcNow.AddMinutes(Math.Clamp(settings.TempPauseMinutes, 1, 15));
            await InsertOverrideAsync(userId, "pause", localDate, true, request, until, null, ct);
        }
        else if (kind == "permanent_request")
        {
            if (!string.Equals(phrase, settings.ReleasePhrase, StringComparison.Ordinal))
                throw new InvalidOperationException("Release phrase did not match");
            var applies = DateTime.UtcNow.AddHours(Math.Clamp(settings.PermanentCoolingHours, 1, 72));
            await InsertOverrideAsync(userId, "permanent_request", localDate, true, request, null, applies, ct);
        }
        else if (kind == "permanent_apply")
        {
            var pending = await GetPendingPermanentAsync(userId, ct)
                ?? throw new InvalidOperationException("No permanent release is cooling off");
            if (pending.AppliesAtUtc.HasValue && pending.AppliesAtUtc.Value > DateTime.UtcNow)
                throw new InvalidOperationException("Permanent release is still cooling off");
            if (!string.Equals(phrase, settings.ReleasePhrase, StringComparison.Ordinal))
                throw new InvalidOperationException("Release phrase did not match");
            config.Enabled = false;
            config.ActiveLock = null;
            config.UpdatedAt = DateTime.UtcNow;
            await _context.PhoneLockConfigs.ReplaceOneAsync(c => c.Id == config.Id, config, cancellationToken: ct);
            await InsertOverrideAsync(userId, "permanent_apply", localDate, true, request, null, null, ct);
        }
        else if (kind == "permanent_cancel")
        {
            await InsertOverrideAsync(userId, "permanent_cancel", localDate, true, request, null, null, ct);
        }
        else
        {
            throw new ArgumentException("kind must be pause, permanent_request, permanent_apply, or permanent_cancel");
        }

        return await GetOverrideStatusAsync(userId, ct);
    }

    private async Task<bool> TryQueueGuardLoosenAsync(
        string userId,
        PhoneLockConfig config,
        UpdatePhoneLockConfigRequest patch,
        string label,
        bool loosening,
        CancellationToken ct)
    {
        if (!loosening || !config.CoolingOff.Enabled) return false;
        await _wave2.QueueLoosenAsync(userId, patch, new List<string> { label }, config, ct);
        return true;
    }

    private static bool IsBannedLooser(BannedInstallSettings current, BannedInstallDto next)
    {
        if (current.Enabled && !next.Enabled) return true;
        if (current.AutoRemove && !next.AutoRemove) return true;
        var currentPkgs = (current.Packages ?? new()).Where(p => p.Enabled)
            .Select(p => DeviceGuardMapper.NormalizePackage(p.PackageName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nextPkgs = (next.Packages ?? new()).Where(p => p.Enabled)
            .Select(p => DeviceGuardMapper.NormalizePackage(p.PackageName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return currentPkgs.Any(p => !nextPkgs.Contains(p));
    }

    private static BannedInstallSettings CloneBanned(BannedInstallSettings src) => new()
    {
        Enabled = src.Enabled,
        AutoRemove = src.AutoRemove,
        Packages = (src.Packages ?? new()).Select(p => new BannedInstallPackage
        {
            PackageName = p.PackageName,
            Label = p.Label,
            Aliases = (p.Aliases ?? new()).ToList(),
            PlaySearchTerms = (p.PlaySearchTerms ?? new()).ToList(),
            Enabled = p.Enabled,
            Builtin = p.Builtin
        }).ToList()
    };

    private async Task InsertOverrideAsync(
        string userId,
        string kind,
        string localDate,
        bool matched,
        PhoneLockOverrideRequest request,
        DateTime? pauseUntil,
        DateTime? appliesAt,
        CancellationToken ct)
    {
        await _context.PhoneLockOverrideLogs.InsertOneAsync(new PhoneLockOverrideLog
        {
            UserId = userId,
            Kind = kind,
            LocalDate = localDate,
            PhraseMatched = matched,
            Source = string.IsNullOrWhiteSpace(request.Source) ? "device" : request.Source.Trim(),
            Note = request.Note,
            AtUtc = DateTime.UtcNow,
            PauseUntilUtc = pauseUntil,
            AppliesAtUtc = appliesAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        }, cancellationToken: ct);
    }

    private async Task<int> CountPausesTodayAsync(string userId, string localDate, CancellationToken ct)
    {
        return (int)await _context.PhoneLockOverrideLogs.CountDocumentsAsync(
            r => r.UserId == userId && r.Kind == "pause" && r.LocalDate == localDate,
            cancellationToken: ct);
    }

    private async Task<DateTime?> GetOverridePauseUntilAsync(string userId, CancellationToken ct)
    {
        var last = await _context.PhoneLockOverrideLogs
            .Find(r => r.UserId == userId && r.Kind == "pause")
            .SortByDescending(r => r.AtUtc)
            .FirstOrDefaultAsync(ct);
        return last?.PauseUntilUtc;
    }

    private async Task<bool> IsOverridePauseActiveAsync(string userId, CancellationToken ct)
    {
        var until = await GetOverridePauseUntilAsync(userId, ct);
        return until.HasValue && until.Value > DateTime.UtcNow;
    }

    private async Task<PhoneLockOverrideLog?> GetPendingPermanentAsync(string userId, CancellationToken ct)
    {
        var lastRequest = await _context.PhoneLockOverrideLogs
            .Find(r => r.UserId == userId && r.Kind == "permanent_request")
            .SortByDescending(r => r.AtUtc)
            .FirstOrDefaultAsync(ct);
        if (lastRequest == null) return null;
        var later = await _context.PhoneLockOverrideLogs
            .Find(r => r.UserId == userId
                       && (r.Kind == "permanent_apply" || r.Kind == "permanent_cancel")
                       && r.AtUtc >= lastRequest.AtUtc)
            .AnyAsync(ct);
        return later ? null : lastRequest;
    }

    private async Task ApplyDuePermanentReleaseAsync(string userId, PhoneLockConfig config, CancellationToken ct)
    {
        var pending = await GetPendingPermanentAsync(userId, ct);
        if (pending?.AppliesAtUtc == null || pending.AppliesAtUtc.Value > DateTime.UtcNow) return;
        // Cooling elapsed; keep pending until the user types the phrase again (permanent_apply).
        _ = userId;
        _ = config;
    }

    private static PhoneLockOverrideDto MapOverride(PhoneLockOverrideLog row) => new()
    {
        Id = row.Id,
        Kind = row.Kind,
        LocalDate = row.LocalDate,
        PhraseMatched = row.PhraseMatched,
        Source = row.Source,
        Note = row.Note,
        AtUtc = row.AtUtc,
        AppliesAtUtc = row.AppliesAtUtc,
        PauseUntilUtc = row.PauseUntilUtc
    };

    private static BannedInstallPackage ToBannedPackage(BannedInstallPackageDto dto) => new()
    {
        PackageName = DeviceGuardMapper.NormalizePackage(dto.PackageName),
        Label = string.IsNullOrWhiteSpace(dto.Label) ? dto.PackageName.Trim() : dto.Label.Trim(),
        Aliases = DeviceGuardMapper.NormalizeList(dto.Aliases),
        PlaySearchTerms = (dto.PlaySearchTerms ?? new()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList(),
        Enabled = dto.Enabled,
        Builtin = dto.Builtin
    };

    private static ProblematicAppPackage ToProblematicPackage(ProblematicAppPackageDto dto) => new()
    {
        PackageName = DeviceGuardMapper.NormalizePackage(dto.PackageName),
        Label = string.IsNullOrWhiteSpace(dto.Label) ? dto.PackageName.Trim() : dto.Label.Trim(),
        Aliases = DeviceGuardMapper.NormalizeList(dto.Aliases),
        Enabled = dto.Enabled,
        Builtin = dto.Builtin
    };
}
