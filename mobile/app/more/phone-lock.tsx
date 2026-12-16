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
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import type {
  OnTrackScore,
  PhoneLockConfig,
  PhoneLockPermissions,
  PhoneLockStatus,
  UsageVsCap,
} from '../../types/phoneLock';
import {
  deleteCap,
  fetchOnTrackScore,
  fetchPhoneLockConfig,
  fetchPhoneLockStatus,
  fetchUsageVsCap,
  manualPhoneLock,
  updatePhoneLockConfig,
  upsertAllowlistEntry,
  upsertCap,
} from '../../services/phoneLockApi';
import {
  getPhoneLockPermissions,
  hasPhoneLockNative,
  openPhoneLockAccessibilitySettings,
  openPhoneLockNotificationSettings,
  openPhoneLockOverlaySettings,
  openPhoneLockUsageAccessSettings,
  startInstantPhoneLock,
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

export default function PhoneLockScreen() {
  const [config, setConfig] = useState<PhoneLockConfig | null>(null);
  const [status, setStatus] = useState<PhoneLockStatus | null>(null);
  const [perms, setPerms] = useState<PhoneLockPermissions | null>(null);
  const [score, setScore] = useState<OnTrackScore | null>(null);
  const [usage, setUsage] = useState<UsageVsCap | null>(null);
  const [busy, setBusy] = useState(false);
  const [newPkg, setNewPkg] = useState('');
  const [capPkg, setCapPkg] = useState('');
  const [capMinutes, setCapMinutes] = useState('30');
  const [instantMinutes, setInstantMinutes] = useState('30');

  const refresh = useCallback(async () => {
    setBusy(true);
    try {
      const [c, s, sc, u] = await Promise.all([
        fetchPhoneLockConfig(),
        fetchPhoneLockStatus(),
        fetchOnTrackScore().catch(() => null),
        fetchUsageVsCap().catch(() => null),
      ]);
      setConfig(c);
      setStatus(s);
      setScore(sc);
      setUsage(u);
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
      const next = await updatePhoneLockConfig(body);
      setConfig(next);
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

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView
        contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={busy} onRefresh={() => void refresh()} />}
      >
        <Text style={styles.hero}>Phone Lock</Text>
        <Text style={styles.sub}>
          Calls-only hardcore lock. Defaults ship disabled until you grant permissions and turn
          schedules on.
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
          {status?.checklistRemaining ? (
            <Text style={styles.meta}>Checklist remaining: {status.checklistRemaining}</Text>
          ) : null}
          {score ? (
            <Text style={styles.meta}>
              On-track today: {score.scorePercent}% ({score.yesCount} yes / {score.noCount} no /{' '}
              {score.missCount} miss)
            </Text>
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
                label="Notifications (on-track heads-up)"
                granted={Boolean(perms?.notifications)}
                onGrant={() => void openPhoneLockNotificationSettings()}
              />
              <Text style={styles.meta}>
                After Accessibility is on, Anchor arms the lock engine. Emergency escape: hold +
                code ({config.emergency.code || 'none'}).
              </Text>
            </>
          )}
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>2. Master + strict</Text>
          <View style={styles.row}>
            <Text style={styles.label}>Enable Phone Lock</Text>
            <Switch
              value={config.enabled}
              onValueChange={(v) => void patch({ enabled: v })}
              trackColor={{ false: colors.border, true: colors.primary }}
            />
          </View>
          <View style={styles.row}>
            <Text style={styles.label}>Strict (block Settings / installer)</Text>
            <Switch
              value={config.strictMode}
              onValueChange={(v) => void patch({ strictMode: v })}
              trackColor={{ false: colors.border, true: colors.primary }}
            />
          </View>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>3. Schedules</Text>
          <View style={styles.row}>
            <View style={{ flex: 1 }}>
              <Text style={styles.label}>Bedtime</Text>
              <Text style={styles.meta}>
                {formatMinutes(config.bedtime.startMinutes)}–
                {formatMinutes(config.bedtime.endMinutes)} (default 00:00–07:15)
              </Text>
            </View>
            <Switch
              value={config.bedtime.enabled}
              onValueChange={(v) =>
                void patch({ bedtime: { ...config.bedtime, enabled: v } })
              }
              trackColor={{ false: colors.border, true: colors.primary }}
            />
          </View>
          <View style={styles.row}>
            <View style={{ flex: 1 }}>
              <Text style={styles.label}>Morning until checklist done</Text>
              <Text style={styles.meta}>Locks until Better-items for today are finished</Text>
            </View>
            <Switch
              value={config.morningUntilChecklist.enabled}
              onValueChange={(v) =>
                void patch({
                  morningUntilChecklist: { ...config.morningUntilChecklist, enabled: v },
                })
              }
              trackColor={{ false: colors.border, true: colors.primary }}
            />
          </View>
          <View style={styles.row}>
            <View style={{ flex: 1 }}>
              <Text style={styles.label}>On-track chime</Text>
              <Text style={styles.meta}>
                Mon–Sat {formatMinutes(config.onTrack.startMinutes)}–
                {formatMinutes(config.onTrack.endMinutes)} every {config.onTrack.intervalMinutes}m
              </Text>
            </View>
            <Switch
              value={config.onTrack.enabled}
              onValueChange={(v) => void patch({ onTrack: { ...config.onTrack, enabled: v } })}
              trackColor={{ false: colors.border, true: colors.primary }}
            />
          </View>
        </View>

        <View style={styles.card}>
          <Text style={styles.section}>4. Instant lock</Text>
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
          <Text style={styles.section}>5. Allowlist</Text>
          <Text style={styles.meta}>
            Phone, Emergency, Contacts, and Anchor are always protected.
          </Text>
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
          <Text style={styles.section}>6. Daily caps (worst apps)</Text>
          <Text style={styles.meta}>
            Reset at {config.dailyCapResetTime} Athens. Seed empty — add caps below.
          </Text>
          {(usage?.apps ?? config.dailyCaps.map((c) => ({
            capId: c.id,
            packageName: c.packageName,
            label: c.label,
            minutesPerDay: c.minutesPerDay,
            usedMinutes: 0,
            remainingMinutes: c.minutesPerDay,
            capHit: false,
          }))).map((row) => (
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
