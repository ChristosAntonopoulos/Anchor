import { useCallback, useEffect, useState } from 'react';
import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  Switch,
  Pressable,
  TextInput,
  Alert,
  RefreshControl,
  Platform,
  Image,
  Linking,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import type {
  EmergencyPassStatus,
  OnTrackScore,
  PendingChange,
  PhoneLockConfig,
  PhoneLockKey,
  PhoneLockPermissions,
  PhoneLockStatus,
  PrintableQr,
  UsageVsCap,
  BannedInstallSettings,
  AdultBlockSettings,
  PrivateDnsSettings,
  OverrideExitSettings,
  ProblematicAppsSettings,
} from '../../types/phoneLock';
import {
  cancelPendingChange,
  deleteCap,
  endFocusSession,
  fetchEmergencyPassStatus,
  fetchOnTrackScore,
  fetchPendingChanges,
  fetchDeviceGuard,
  fetchPhoneLockConfig,
  fetchPhoneLockKeys,
  fetchPhoneLockStatus,
  fetchPrintableQr,
  fetchUsageVsCap,
  manualPhoneLock,
  updateAdultBlock,
  updateBannedInstall,
  updatePrivateDns,
  updateOverrideExit,
  registerPhoneLockKey,
  rotatePhoneLockKey,
  startFocusSession,
  updatePhoneLockConfig,
  updatePhoneLockConfigDetailed,
  upsertAllowlistEntry,
  upsertCap,
  useEmergencyPass,
} from '../../services/phoneLockApi';
import {
  endNativeFocus,
  getPhoneLockPermissions,
  hasPhoneLockNative,
  openNativeScanKey,
  openPhoneLockAccessibilitySettings,
  openPhoneLockNotificationPolicySettings,
  openPhoneLockNotificationSettings,
  openPhoneLockOverlaySettings,
  openPhoneLockUsageAccessSettings,
  openPhoneLockWriteSettings,
  startInstantPhoneLock,
  startNativeFocus,
  syncPhoneLockFromApi,
} from '../../services/phoneLockNative';
import { formatMinutes } from '../../utils/phoneLockFormat';

function PermRow({
  label,
  granted,
  onGrant,
}: {
  label: string;
  granted: boolean;
  onGrant: () => void;
}) {
  return (
    <Pressable onPress={onGrant} style={styles.permRow}>
      <View style={{ flex: 1 }}>
        <Text style={styles.permLabel}>{label}</Text>
        <Text style={[styles.permStatus, granted ? styles.ok : styles.missing]}>
          {granted ? 'Granted' : 'Missing — tap to open settings'}
        </Text>
      </View>
    </Pressable>
  );
}

function ToggleRow({
  label,
  meta,
  value,
  onChange,
}: {
  label: string;
  meta?: string;
  value: boolean;
  onChange: (v: boolean) => void;
}) {
  return (
    <View style={styles.row}>
      <View style={{ flex: 1 }}>
        <Text style={styles.label}>{label}</Text>
        {meta ? <Text style={styles.meta}>{meta}</Text> : null}
      </View>
      <Switch
        value={value}
        onValueChange={onChange}
        trackColor={{ false: colors.border, true: colors.primary }}
      />
    </View>
  );
}

function formatCountdown(seconds?: number | null): string {
  if (seconds == null || seconds <= 0) return 'due';
  const d = Math.floor(seconds / 86400);
  const h = Math.floor((seconds % 86400) / 3600);
  if (d > 0) return `${d}d ${h}h`;
  const m = Math.floor((seconds % 3600) / 60);
  return `${h}h ${m}m`;
}

export default function PhoneLockScreen() {
  const [config, setConfig] = useState<PhoneLockConfig | null>(null);
  const [status, setStatus] = useState<PhoneLockStatus | null>(null);
  const [perms, setPerms] = useState<PhoneLockPermissions | null>(null);
  const [score, setScore] = useState<OnTrackScore | null>(null);
  const [usage, setUsage] = useState<UsageVsCap | null>(null);
  const [keys, setKeys] = useState<PhoneLockKey[]>([]);
  const [pending, setPending] = useState<PendingChange[]>([]);
  const [pass, setPass] = useState<EmergencyPassStatus | null>(null);
  const [printable, setPrintable] = useState<PrintableQr | null>(null);
  const [busy, setBusy] = useState(false);
  const [newPkg, setNewPkg] = useState('');
  const [capPkg, setCapPkg] = useState('');
  const [capMinutes, setCapMinutes] = useState('30');
  const [instantMinutes, setInstantMinutes] = useState('30');
  const [focusNote, setFocusNote] = useState('');
  const [frictionPkg, setFrictionPkg] = useState('');
  const [bannedInstall, setBannedInstall] = useState<BannedInstallSettings | null>(null);
  const [adultBlock, setAdultBlock] = useState<AdultBlockSettings | null>(null);
  const [problematicApps, setProblematicApps] = useState<ProblematicAppsSettings | null>(null);
  const [privateDns, setPrivateDns] = useState<PrivateDnsSettings | null>(null);
  const [overrideExit, setOverrideExit] = useState<OverrideExitSettings | null>(null);
  const [dnsHostname, setDnsHostname] = useState('family-filter-dns.cleanbrowsing.org');

  const refresh = useCallback(async () => {
    setBusy(true);
    try {
      const [c, s, sc, u, k, p, ep, guard] = await Promise.all([
        fetchPhoneLockConfig(),
        fetchPhoneLockStatus(),
        fetchOnTrackScore().catch(() => null),
        fetchUsageVsCap().catch(() => null),
        fetchPhoneLockKeys().catch(() => []),
        fetchPendingChanges().catch(() => []),
        fetchEmergencyPassStatus().catch(() => null),
        fetchDeviceGuard().catch(() => null),
      ]);
      setConfig(c);
      setStatus(s);
      setScore(sc);
      setUsage(u);
      setKeys(k);
      setPending(p.length ? p : c.pending ?? []);
      setPass(ep);
      setBannedInstall(guard?.bannedInstall ?? c.bannedInstall ?? null);
      setAdultBlock(guard?.adultBlock ?? c.adultBlock ?? null);
      setProblematicApps(guard?.problematicApps ?? c.problematicApps ?? null);
      const dns = guard?.privateDns ?? c.privateDns ?? s.privateDns ?? null;
      setPrivateDns(dns);
      if (dns?.hostname) setDnsHostname(dns.hostname);
      setOverrideExit(guard?.overrideExit ?? c.overrideExit ?? s.overrideExit ?? null);
      if (hasPhoneLockNative()) {
        await syncPhoneLockFromApi();
        setPerms(await getPhoneLockPermissions());
      }
    } catch (error) {
      Alert.alert('Phone Lock', error instanceof Error ? error.message : 'Could not load');
    } finally {
      setBusy(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const patch = async (body: Record<string, unknown>) => {
    setBusy(true);
    try {
      const result = await updatePhoneLockConfigDetailed(body);
      setConfig(result.config);
      setPending(result.pending);
      if (result.queuedLoosen?.length) {
        Alert.alert(
          'Cooling-off',
          `Looser change queued (${result.queuedLoosen.join(', ')}). Applies after ${
            result.config.coolingOff?.days ?? 7
          } days unless cancelled.`
        );
      }
      setStatus(await fetchPhoneLockStatus());
      if (hasPhoneLockNative()) await syncPhoneLockFromApi();
    } catch (error) {
      Alert.alert('Save failed', error instanceof Error ? error.message : 'Unknown error');
    } finally {
      setBusy(false);
    }
  };

  if (!config) {
    return (
      <SafeAreaView style={styles.container}>
        <Text style={styles.loading}>Loading Phone Lock…</Text>
      </SafeAreaView>
    );
  }

  const physicalKey = config.physicalKey ?? {
    enabled: false,
    requireForUnlock: true,
    requireForLoosen: true,
    allowEmergencyEscape: true,
  };
  const coolingOff = config.coolingOff ?? { enabled: false, days: 7 };
  const emergencyPass = config.emergencyPass ?? { enabled: false, minutes: 15, perWeek: 1 };
  const missionAlarm = config.missionAlarm ?? {
    enabled: false,
    alarmMinutes: 7 * 60 + 15,
    reRingMinutes: 5,
    soundSeconds: 8,
  };
  const focusSession = config.focusSession ?? { enabled: false, defaultMinutes: 30 };
  const friction = config.friction ?? {
    enabled: false,
    baseWaitSeconds: 5,
    incrementSeconds: 5,
    maxWaitSeconds: 60,
    frictionPackages: [],
    dailyDeviceUnlockCap: 40,
    dailyAppOpenCap: 12,
    enforceCaps: true,
  };
  const habitPrice = config.habitPrice ?? {
    enabled: false,
    bedtimeEarlierMinutes: 30,
    capsPercentReduction: 20,
    eodMinutes: 23 * 60,
  };
  const windDown = config.windDown ?? {
    enabled: false,
    startMinutes: 23 * 60 + 30,
    endMinutes: 7 * 60 + 15,
    dnd: true,
    dim: true,
    greyscale: true,
    dimBrightness: 0.15,
  };

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={busy} onRefresh={() => void refresh()} />}
      >
        <Text style={styles.hero}>Phone Lock</Text>
        <Text style={styles.sub}>
          One lock surface: calls-only, daily caps, Play bans, adult filter, morning/night routine.
          Distraction Guard enforcement lives here. Escape code is set in config.emergency (API).
        </Text>

        <View style={styles.card}>
          <Text style={styles.section}>Status</Text>
          <Text style={styles.body}>
            {status?.lockActive
              ? `LOCKED — ${status.reason}`
              : config.enabled
                ? 'Armed — waiting for schedule / instant lock'
                : 'Disarmed (master off)'}
          </Text>
          {status?.remainingSeconds != null ? (
            <Text style={styles.meta}>Time left: {Math.ceil(status.remainingSeconds / 60)} min</Text>
          ) : null}
          {status?.todayConsequence?.active ? (
            <Text style={styles.meta}>Consequence: {status.todayConsequence.summary}</Text>
          ) : null}
          {status?.activeFocus?.active ? (
            <Text style={styles.meta}>
              Focus active — {Math.ceil((status.activeFocus.remainingSeconds ?? 0) / 60)} min left
            </Text>
          ) : null}
          {score ? (
            <Text style={styles.meta}>
              On-track today: {score.scorePercent}% ({score.yesCount} yes / {score.noCount} no /{' '}
              {score.missCount} miss)
            </Text>
          ) : null}
          {status?.counters ? (
            <Text style={styles.meta}>
              Unlocks today: {status.counters.deviceUnlocks}/{status.counters.deviceUnlockCap}
            </Text>
          ) : null}
          {status?.overridePauseActive ? (
            <Text style={styles.meta}>
              Override pause active until {status.overridePauseUntilUtc ?? 'soon'}
            </Text>
          ) : null}
          {hasPhoneLockNative() ? (
            <>
              <Text style={styles.meta}>
                Armed: {perms?.masterArmed ? 'Accessibility live' : 'Accessibility off'} · heartbeat{' '}
                {perms?.heartbeatFresh ? 'fresh' : 'stale'}
                {perms?.tamperActive ? ' · tamper detected' : ''}
              </Text>
            </>
          ) : null}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>1. Android permissions</Text>
          {!hasPhoneLockNative() || Platform.OS !== 'android' ? (
            <Text style={styles.body}>Native Phone Lock is Android-only.</Text>
          ) : (
            <>
              <PermRow
                label="Accessibility (required for hardcore block)"
                granted={Boolean(perms?.accessibility)}
                onGrant={() => void openPhoneLockAccessibilitySettings()}
              />
              <PermRow
                label="Usage access (daily caps + monitoring)"
                granted={Boolean(perms?.usageAccess)}
                onGrant={() => void openPhoneLockUsageAccessSettings()}
              />
              <PermRow
                label="Display over other apps"
                granted={Boolean(perms?.overlay)}
                onGrant={() => void openPhoneLockOverlaySettings()}
              />
              <PermRow
                label="Notifications (on-track / mission alarm)"
                granted={Boolean(perms?.notifications)}
                onGrant={() => void openPhoneLockNotificationSettings()}
              />
              <PermRow
                label="Exact alarms (mission alarm)"
                granted={Boolean(perms?.exactAlarm)}
                onGrant={() => void Linking.openSettings()}
              />
              <PermRow
                label="DND access (wind-down)"
                granted={Boolean(perms?.notificationPolicy)}
                onGrant={() => void openPhoneLockNotificationPolicySettings()}
              />
              <PermRow
                label="Write settings (dim)"
                granted={Boolean(perms?.writeSettings)}
                onGrant={() => void openPhoneLockWriteSettings()}
              />
              <PermRow
                label={`Private DNS (${perms?.privateDnsHostname || privateDns?.hostname || 'family-filter-dns.cleanbrowsing.org'})`}
                granted={Boolean(perms?.privateDns)}
                onGrant={() => void Linking.openSettings()}
              />
              <PermRow
                label="Device Owner (silent hide / DNS lock)"
                granted={Boolean(perms?.deviceOwner)}
                onGrant={() =>
                  Alert.alert(
                    'Device Owner',
                    `Factory-reset the phone, then run:\n\n${
                      perms?.deviceOwnerAdb ||
                      'adb shell dpm set-device-owner com.pos.mobile/.PhoneLockReceiver'
                    }\n\nWithout Device Owner, Play bans still prompt uninstall and Chrome inspect remains the adult fallback.`
                  )
                }
              />
              <Text style={styles.meta}>
                NFC hardware: {perms?.nfc ? 'available' : 'none'}. Camera for QR:{' '}
                {perms?.camera ? 'granted' : 'needed when scanning'}. Greyscale needs secure-settings
                (usually unavailable — app reports what’s missing). Device Owner ADB:{' '}
                {perms?.deviceOwnerAdb ||
                  'adb shell dpm set-device-owner com.pos.mobile/.PhoneLockReceiver'}
              </Text>
            </>
          )}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>Install + Chrome guard</Text>
          <Text style={styles.body}>
            These stay on even when Phone Lock is off. Lists live on the API so packages and
            domains can change without a new APK. Private DNS is the adult filter; Chrome URL
            inspect is the fallback. Accessibility must stay enabled.
          </Text>
          <ToggleRow
            label="Block banned Play installs"
            meta={(bannedInstall?.packages ?? [])
              .filter((p) => p.enabled)
              .map((p) => p.label || p.packageName)
              .join(', ') || 'Boo, WhatsApp, WhatsApp Business'}
            value={bannedInstall?.enabled ?? true}
            onChange={(v) => {
              void updateBannedInstall({ enabled: v }).then((next) => {
                setBannedInstall(next);
                if (hasPhoneLockNative()) void syncPhoneLockFromApi();
              });
            }}
          />
          <ToggleRow
            label="Auto-remove if installed"
            meta="Starts the system uninstall prompt. Silent uninstall needs Device Owner."
            value={bannedInstall?.autoRemove ?? true}
            onChange={(v) => {
              void updateBannedInstall({ autoRemove: v }).then(setBannedInstall);
            }}
          />
          <ToggleRow
            label="Block adult sites in Chrome"
            meta={`${adultBlock?.domains?.length ?? 0} domains · includes incognito when the address bar is visible`}
            value={adultBlock?.enabled ?? true}
            onChange={(v) => {
              void updateAdultBlock({ enabled: v }).then(setAdultBlock);
            }}
          />
          <Text style={styles.body}>
            In-app Rescue / Motivation / Random overlay:{' '}
            {(problematicApps?.packages ?? [])
              .filter((p) => p.enabled)
              .map((p) => p.label || p.packageName)
              .join(', ') || 'Chrome, Instagram'}
            . Docks as a vertical stack on the left edge so bottom controls stay free; drag to move or switch sides. Shown while Accessibility is on, even if Phone Lock is off. List lives on the API.
          </Text>
          <ToggleRow
            label="Private DNS adult filter"
            meta={privateDns?.hostname || 'family-filter-dns.cleanbrowsing.org'}
            value={privateDns?.enabled ?? true}
            onChange={(v) => {
              void updatePrivateDns({ enabled: v }).then((next) => {
                setPrivateDns(next);
                if (hasPhoneLockNative()) void syncPhoneLockFromApi();
              });
            }}
          />
          <View style={styles.row}>
            <TextInput
              style={[styles.input, { flex: 1 }]}
              value={dnsHostname}
              onChangeText={setDnsHostname}
              autoCapitalize="none"
              placeholder="family-filter-dns.cleanbrowsing.org"
              placeholderTextColor={colors.textSecondary}
            />
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                const host = dnsHostname.trim().toLowerCase();
                if (!host) return;
                const provider = host.includes('nextdns')
                  ? 'nextdns'
                  : host.includes('controld')
                    ? 'controld'
                    : host.includes('cleanbrowsing')
                      ? 'cleanbrowsing'
                      : 'custom';
                void updatePrivateDns({ hostname: host, provider, enabled: true }).then((next) => {
                  setPrivateDns(next);
                  setDnsHostname(next.hostname);
                  if (hasPhoneLockNative()) void syncPhoneLockFromApi();
                });
              }}
            >
              <Text style={styles.secondaryBtnText}>Save DNS</Text>
            </Pressable>
          </View>
          <ToggleRow
            label="Emergency override exit"
            meta={`Volume up+down ${Math.round((overrideExit?.chordHoldMs ?? 5000) / 1000)}s or hidden hold ${Math.round((overrideExit?.hiddenHoldMs ?? 10000) / 1000)}s. Pause ${overrideExit?.tempPauseMinutes ?? 15}m once/day after ${overrideExit?.countdownSeconds ?? 60}s. Permanent release cools ${overrideExit?.permanentCoolingHours ?? 24}h.`}
            value={overrideExit?.enabled ?? true}
            onChange={(v) => {
              void updateOverrideExit({ enabled: v }).then(setOverrideExit);
            }}
          />
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>2. Master + strict</Text>
          <ToggleRow
            label="Enable Phone Lock"
            value={config.enabled}
            onChange={(v) => void patch({ enabled: v })}
          />
          <ToggleRow
            label="Strict (block Settings / installer)"
            value={config.strictMode}
            onChange={(v) => void patch({ strictMode: v })}
          />
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>3. Physical key (NFC / QR)</Text>
          <ToggleRow
            label="Require physical key"
            meta="Unlock early / loosen settings via registered NFC or QR"
            value={physicalKey.enabled}
            onChange={(v) => void patch({ physicalKey: { ...physicalKey, enabled: v } })}
          />
          {keys.map((k) => (
            <View key={k.id} style={styles.capRow}>
              <View style={{ flex: 1 }}>
                <Text style={styles.label}>
                  {k.label} · {k.kind.toUpperCase()}
                </Text>
                <Text style={styles.meta}>{k.tokenHint}</Text>
              </View>
              {k.kind === 'qr' ? (
                <Pressable
                  onPress={() => {
                    void rotatePhoneLockKey(k.id).then(() => refresh());
                  }}
                >
                  <Text style={styles.secondaryBtnText}>Rotate</Text>
                </Pressable>
              ) : null}
            </View>
          ))}
          <View style={styles.row}>
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                void registerPhoneLockKey({ kind: 'qr', label: 'Printable QR' }).then(() =>
                  refresh()
                );
              }}
            >
              <Text style={styles.secondaryBtnText}>Mint QR</Text>
            </Pressable>
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                void openNativeScanKey('register');
              }}
            >
              <Text style={styles.secondaryBtnText}>Scan / NFC</Text>
            </Pressable>
            <Pressable
              style={styles.primaryBtn}
              onPress={() => {
                void fetchPrintableQr().then(setPrintable);
              }}
            >
              <Text style={styles.primaryBtnText}>Printable</Text>
            </Pressable>
          </View>
          {printable ? (
            <View style={{ gap: 8, alignItems: 'center' }}>
              <Image
                source={{ uri: printable.qrImageUrl }}
                style={{ width: 200, height: 200, backgroundColor: '#fff' }}
              />
              <Text style={styles.meta} selectable>
                {printable.payload}
              </Text>
            </View>
          ) : null}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>4. Cooling-off ({coolingOff.days}d on loosen)</Text>
          <ToggleRow
            label="7-day cooling-off"
            meta="Easier changes queue; tightening applies now"
            value={coolingOff.enabled}
            onChange={(v) => void patch({ coolingOff: { ...coolingOff, enabled: v } })}
          />
          {pending.map((p) => (
            <View key={p.id} style={styles.capRow}>
              <View style={{ flex: 1 }}>
                <Text style={styles.label}>{p.summary}</Text>
                <Text style={styles.meta}>Applies in {formatCountdown(p.countdownSeconds)}</Text>
              </View>
              <Pressable
                onPress={() => {
                  void cancelPendingChange(p.id).then(setPending);
                }}
              >
                <Text style={styles.danger}>Cancel</Text>
              </Pressable>
            </View>
          ))}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>5. Emergency pass (1× / week)</Text>
          <ToggleRow
            label="Weekly emergency pass"
            meta={`Default ${emergencyPass.minutes} min unlock`}
            value={emergencyPass.enabled}
            onChange={(v) => void patch({ emergencyPass: { ...emergencyPass, enabled: v } })}
          />
          {pass ? (
            <Text style={styles.meta}>
              {pass.weekKey}: used {pass.usedCount}/{pass.perWeek}
              {pass.available ? ' — available' : ' — exhausted'}
            </Text>
          ) : null}
          <Pressable
            style={styles.primaryBtn}
            onPress={() => {
              void useEmergencyPass({ source: 'in_app' })
                .then(() => refresh())
                .catch((e) => Alert.alert('Pass', e instanceof Error ? e.message : 'Failed'));
            }}
          >
            <Text style={styles.primaryBtnText}>Use emergency pass</Text>
          </Pressable>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>6. Mission alarm</Text>
          <ToggleRow
            label="Mission alarm"
            meta={`Exact ${formatMinutes(missionAlarm.alarmMinutes)} — stop by scanning key in another room`}
            value={missionAlarm.enabled}
            onChange={(v) => void patch({ missionAlarm: { ...missionAlarm, enabled: v } })}
          />
          {status?.missionAlarmStatus ? (
            <Text style={styles.meta}>
              Today: {status.missionAlarmStatus.ackedToday ? 'acked' : 'not acked'}
              {status.missionAlarmStatus.ringing ? ' · RINGING' : ''}
            </Text>
          ) : null}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>7. Focus session</Text>
          <ToggleRow
            label="Focus sessions"
            meta={`One-tap ${focusSession.defaultMinutes} min; non-allowlisted open fails → lock rest`}
            value={focusSession.enabled}
            onChange={(v) => void patch({ focusSession: { ...focusSession, enabled: v } })}
          />
          <View style={styles.row}>
            <Pressable
              style={styles.primaryBtn}
              onPress={() => {
                void (async () => {
                  await updatePhoneLockConfig({ enabled: true });
                  await startFocusSession(focusSession.defaultMinutes);
                  if (hasPhoneLockNative()) await startNativeFocus(focusSession.defaultMinutes);
                  await refresh();
                })();
              }}
            >
              <Text style={styles.primaryBtnText}>Start focus</Text>
            </Pressable>
          </View>
          {status?.activeFocus?.active ? (
            <>
              <TextInput
                style={styles.input}
                value={focusNote}
                onChangeText={setFocusNote}
                placeholder="What did you finish?"
                placeholderTextColor={colors.textSecondary}
              />
              <Pressable
                style={styles.secondaryBtn}
                onPress={() => {
                  void (async () => {
                    await endFocusSession(focusNote.trim() || undefined);
                    if (hasPhoneLockNative()) await endNativeFocus(focusNote.trim() || undefined);
                    setFocusNote('');
                    await refresh();
                  })();
                }}
              >
                <Text style={styles.secondaryBtnText}>End focus + log</Text>
              </Pressable>
            </>
          ) : null}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>8. Friction + pickup caps</Text>
          <ToggleRow
            label="Pause before bad apps"
            meta={`${friction.baseWaitSeconds}s +${friction.incrementSeconds}s per open · unlocks ${friction.dailyDeviceUnlockCap}/day · opens ${friction.dailyAppOpenCap}/app`}
            value={friction.enabled}
            onChange={(v) => void patch({ friction: { ...friction, enabled: v } })}
          />
          {(friction.frictionPackages ?? []).map((pkg) => (
            <Text key={pkg} style={styles.listItem}>
              {pkg}
            </Text>
          ))}
          <View style={styles.row}>
            <TextInput
              style={[styles.input, { flex: 1 }]}
              value={frictionPkg}
              onChangeText={setFrictionPkg}
              autoCapitalize="none"
              placeholder="com.example.app"
              placeholderTextColor={colors.textSecondary}
            />
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                if (!frictionPkg.trim()) return;
                const next = Array.from(
                  new Set([...(friction.frictionPackages ?? []), frictionPkg.trim().toLowerCase()])
                );
                void patch({ friction: { ...friction, frictionPackages: next } }).then(() =>
                  setFrictionPkg('')
                );
              }}
            >
              <Text style={styles.secondaryBtnText}>Add</Text>
            </Pressable>
          </View>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>9. Price for missed habits</Text>
          <ToggleRow
            label="Next-day consequence"
            meta={`+${habitPrice.bedtimeEarlierMinutes}m earlier bedtime or caps −${habitPrice.capsPercentReduction}%`}
            value={habitPrice.enabled}
            onChange={(v) => void patch({ habitPrice: { ...habitPrice, enabled: v } })}
          />
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>10. Bedtime wind-down</Text>
          <ToggleRow
            label="Wind-down"
            meta={`From ${formatMinutes(windDown.startMinutes)} — DND + dim + greyscale if possible`}
            value={windDown.enabled}
            onChange={(v) => void patch({ windDown: { ...windDown, enabled: v } })}
          />
          {status?.windDownStatus?.missing?.length ? (
            <Text style={styles.meta}>Missing: {status.windDownStatus.missing.join('; ')}</Text>
          ) : (
            <Text style={styles.meta}>Capability reported on device sync.</Text>
          )}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>11. Schedules (wave 1)</Text>
          <ToggleRow
            label="Bedtime"
            meta={`${formatMinutes(config.bedtime.startMinutes)}–${formatMinutes(config.bedtime.endMinutes)}`}
            value={config.bedtime.enabled}
            onChange={(v) => void patch({ bedtime: { ...config.bedtime, enabled: v } })}
          />
          <ToggleRow
            label="Morning until checklist done"
            value={config.morningUntilChecklist.enabled}
            onChange={(v) =>
              void patch({
                morningUntilChecklist: { ...config.morningUntilChecklist, enabled: v },
              })
            }
          />
          <ToggleRow
            label="On-track chime"
            meta={`Mon–Sat ${formatMinutes(config.onTrack.startMinutes)}–${formatMinutes(config.onTrack.endMinutes)}`}
            value={config.onTrack.enabled}
            onChange={(v) => void patch({ onTrack: { ...config.onTrack, enabled: v } })}
          />
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>12. Instant lock</Text>
          <View style={styles.row}>
            <TextInput
              style={styles.input}
              keyboardType="number-pad"
              value={instantMinutes}
              onChangeText={setInstantMinutes}
              placeholder="Minutes"
              placeholderTextColor={colors.textSecondary}
            />
            <Pressable
              style={styles.primaryBtn}
              onPress={() => {
                const mins = Number(instantMinutes) || 30;
                void (async () => {
                  await updatePhoneLockConfig({ enabled: true });
                  await manualPhoneLock({
                    reason: 'Instant focus lock',
                    minutes: mins,
                    source: 'instant',
                  });
                  if (hasPhoneLockNative()) {
                    await startInstantPhoneLock(mins, 'Instant focus lock');
                  }
                  await refresh();
                })();
              }}
            >
              <Text style={styles.primaryBtnText}>Start lock</Text>
            </Pressable>
          </View>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>13. Allowlist</Text>
          <Text style={styles.meta}>Phone, Emergency, Contacts, and Anchor are always protected.</Text>
          {config.allowlist.map((entry) => (
            <Text key={entry.packageName} style={styles.listItem}>
              {entry.label} · {entry.packageName}
              {entry.builtin ? ' (built-in)' : ''}
            </Text>
          ))}
          <View style={styles.row}>
            <TextInput
              style={[styles.input, { flex: 1 }]}
              value={newPkg}
              onChangeText={setNewPkg}
              autoCapitalize="none"
              placeholder="com.example.app"
              placeholderTextColor={colors.textSecondary}
            />
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                if (!newPkg.trim()) return;
                void upsertAllowlistEntry({ packageName: newPkg.trim() }).then(() => {
                  setNewPkg('');
                  return refresh();
                });
              }}
            >
              <Text style={styles.secondaryBtnText}>Add</Text>
            </Pressable>
          </View>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>14. Daily caps (worst apps)</Text>
          <Text style={styles.meta}>
            Reset at {config.dailyCapResetTime} Athens. Usage reports even when hard lock is off.
            WhatsApp stays banned — no 30-minute cap.
          </Text>
          {(
            usage?.apps ??
            config.dailyCaps.map((c) => ({
              capId: c.id,
              packageName: c.packageName,
              label: c.label,
              minutesPerDay: c.minutesPerDay,
              usedMinutes: 0,
              remainingMinutes: c.minutesPerDay,
              capHit: false,
            }))
          ).map((row) => (
            <View key={row.capId || row.packageName} style={styles.capRow}>
              <View style={{ flex: 1 }}>
                <Text style={styles.label}>{row.label || row.packageName}</Text>
                <Text style={styles.meta}>
                  {row.usedMinutes}/{row.minutesPerDay} min
                  {row.capHit ? ' — LOCKED today' : ''}
                </Text>
              </View>
              <Pressable
                onPress={() => {
                  void deleteCap(row.capId).then(() => refresh());
                }}
              >
                <Text style={styles.danger}>Remove</Text>
              </Pressable>
            </View>
          ))}
          <View style={styles.row}>
            <TextInput
              style={[styles.input, { flex: 1 }]}
              value={capPkg}
              onChangeText={setCapPkg}
              autoCapitalize="none"
              placeholder="package"
              placeholderTextColor={colors.textSecondary}
            />
            <TextInput
              style={[styles.input, { width: 64 }]}
              value={capMinutes}
              onChangeText={setCapMinutes}
              keyboardType="number-pad"
              placeholder="min"
              placeholderTextColor={colors.textSecondary}
            />
            <Pressable
              style={styles.secondaryBtn}
              onPress={() => {
                if (!capPkg.trim()) return;
                void upsertCap({
                  packageName: capPkg.trim(),
                  minutesPerDay: Number(capMinutes) || 30,
                }).then(() => {
                  setCapPkg('');
                  return refresh();
                });
              }}
            >
              <Text style={styles.secondaryBtnText}>Add</Text>
            </Pressable>
          </View>
        </View>
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.l, paddingBottom: spacing.xl * 2, gap: spacing.m },
  loading: { padding: spacing.l, color: colors.textSecondary },
  hero: {
    fontSize: 28,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
  },
  sub: { color: colors.textSecondary, fontSize: 14, lineHeight: 20 },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.m,
    padding: spacing.m,
    gap: spacing.s,
  },
  section: {
    fontSize: 16,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
    marginBottom: 4,
  },
  body: { color: colors.textPrimary, fontSize: 15 },
  meta: { color: colors.textSecondary, fontSize: 12, lineHeight: 16 },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.s,
    justifyContent: 'space-between',
  },
  label: { color: colors.textPrimary, fontSize: 14, flexShrink: 1 },
  permRow: {
    paddingVertical: spacing.s,
    borderBottomWidth: StyleSheet.hairlineWidth,
    borderBottomColor: colors.border,
  },
  permLabel: { color: colors.textPrimary, fontSize: 14 },
  permStatus: { fontSize: 12, marginTop: 2 },
  ok: { color: '#2F9E6B' },
  missing: { color: '#B4533A' },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.s,
    paddingHorizontal: 10,
    paddingVertical: 8,
    color: colors.textPrimary,
    minWidth: 72,
  },
  primaryBtn: {
    backgroundColor: colors.primary,
    paddingHorizontal: 14,
    paddingVertical: 10,
    borderRadius: borderRadius.s,
  },
  primaryBtnText: { color: '#fff', fontWeight: typography.fontWeight.semibold },
  secondaryBtn: {
    backgroundColor: colors.background,
    paddingHorizontal: 12,
    paddingVertical: 10,
    borderRadius: borderRadius.s,
    borderWidth: 1,
    borderColor: colors.border,
  },
  secondaryBtnText: { color: colors.textPrimary },
  listItem: { color: colors.textSecondary, fontSize: 12 },
  capRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.s },
  danger: { color: '#B4533A', fontSize: 13 },
});
