import {
  View,
  Text,
  StyleSheet,
  FlatList,
  TextInput,
  Pressable,
  Switch,
  ActivityIndicator,
  Alert,
  RefreshControl,
} from 'react-native';
import { useCallback, useEffect, useState } from 'react';
import { useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import type { MotivationClip, MotivationSettings } from '../../types/motivation';
import {
  createMotivationClipFromUrl,
  deleteMotivationClip,
  getMotivationSettings,
  listMotivationClips,
  motivationFromUrlErrorMessage,
  patchMotivationClip,
  reorderMotivationClips,
  updateMotivationSettings,
} from '../../services/motivationApi';

export default function MotivationManagerScreen() {
  const router = useRouter();
  const [clips, setClips] = useState<MotivationClip[]>([]);
  const [settings, setSettings] = useState<MotivationSettings>({ morningBackgroundEnabled: true });
  const [url, setUrl] = useState('');
  const [loading, setLoading] = useState(true);
  const [importing, setImporting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editTitle, setEditTitle] = useState('');

  const load = useCallback(async () => {
    try {
      setError(null);
      const [list, s] = await Promise.all([listMotivationClips(), getMotivationSettings()]);
      setClips(list);
      setSettings(s);
    } catch {
      setError('Could not load clips.');
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const onImport = async () => {
    const trimmed = url.trim();
    if (!trimmed) {
      setError('Paste a video URL first.');
      return;
    }
    setImporting(true);
    setError(null);
    try {
      await createMotivationClipFromUrl(trimmed);
      setUrl('');
      await load();
    } catch (err) {
      setError(motivationFromUrlErrorMessage(err));
    } finally {
      setImporting(false);
    }
  };

  const startRename = (clip: MotivationClip) => {
    setEditingId(clip.id);
    setEditTitle(clip.title);
  };

  const saveRename = async (id: string) => {
    const title = editTitle.trim();
    setEditingId(null);
    if (!title) return;
    try {
      await patchMotivationClip(id, { title });
      await load();
    } catch {
      setError('Rename failed.');
    }
  };

  const toggleEnabled = async (clip: MotivationClip) => {
    try {
      await patchMotivationClip(clip.id, { enabled: !clip.enabled });
      await load();
    } catch {
      setError('Could not update clip.');
    }
  };

  const onDelete = (clip: MotivationClip) => {
    Alert.alert('Delete clip?', clip.title, [
      { text: 'Cancel', style: 'cancel' },
      {
        text: 'Delete',
        style: 'destructive',
        onPress: () => {
          void deleteMotivationClip(clip.id)
            .then(() => load())
            .catch(() => setError('Delete failed.'));
        },
      },
    ]);
  };

  const move = async (index: number, dir: -1 | 1) => {
    const next = index + dir;
    if (next < 0 || next >= clips.length) return;
    const ids = clips.map((c) => c.id);
    const tmp = ids[index];
    ids[index] = ids[next];
    ids[next] = tmp;
    try {
      const list = await reorderMotivationClips(ids);
      setClips(list);
    } catch {
      setError('Reorder failed.');
    }
  };

  const toggleBackground = async (value: boolean) => {
    setSettings((s) => ({ ...s, morningBackgroundEnabled: value }));
    try {
      const updated = await updateMotivationSettings({ morningBackgroundEnabled: value });
      setSettings(updated);
    } catch {
      setError('Could not save setting.');
      void load();
    }
  };

  const enabledExist = clips.some((c) => c.enabled !== false);

  if (loading) {
    return (
      <LinearGradient
        colors={gradients.background.colors}
        start={gradients.background.start}
        end={gradients.background.end}
        style={styles.container}
      >
        <SafeAreaView style={styles.container}>
          <ActivityIndicator color={colors.primary} style={{ marginTop: spacing.xl }} />
        </SafeAreaView>
      </LinearGradient>
    );
  }

  return (
    <LinearGradient
      colors={gradients.background.colors}
      start={gradients.background.start}
      end={gradients.background.end}
      style={styles.container}
    >
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <FlatList
          data={clips}
          keyExtractor={(item) => item.id}
          contentContainerStyle={styles.list}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={() => {
                setRefreshing(true);
                void load();
              }}
            />
          }
          ListHeaderComponent={
            <View style={styles.header}>
              <Text style={styles.sectionTitle}>Import from URL</Text>
              <TextInput
                style={styles.input}
                value={url}
                onChangeText={setUrl}
                placeholder="https://…"
                placeholderTextColor={colors.textSecondary}
                autoCapitalize="none"
                autoCorrect={false}
                editable={!importing}
              />
              <Pressable
                style={[styles.primaryBtn, importing && styles.disabled]}
                onPress={() => void onImport()}
                disabled={importing}
                accessibilityLabel="Import clip from URL"
              >
                {importing ? (
                  <ActivityIndicator color="#fff" />
                ) : (
                  <Text style={styles.primaryText}>Import</Text>
                )}
              </Pressable>
              {error ? <Text style={styles.error}>{error}</Text> : null}

              <Text style={[styles.sectionTitle, { marginTop: spacing.l }]}>Morning background</Text>
              <View style={styles.settingRow}>
                <View style={styles.settingCopy}>
                  <Text style={styles.settingLabel}>Play during morning</Text>
                  <Text style={styles.settingDesc}>
                    {enabledExist
                      ? 'When on, a random enabled clip plays as audio while Morning is active.'
                      : 'Add an enabled clip to use morning background audio.'}
                  </Text>
                </View>
                <Switch
                  value={settings.morningBackgroundEnabled}
                  onValueChange={(v) => void toggleBackground(v)}
                  trackColor={{ false: colors.border, true: colors.primary }}
                  thumbColor={colors.surface}
                />
              </View>

              <Pressable
                style={styles.linkBtn}
                onPress={() => router.push('/motivation' as any)}
                accessibilityLabel="Open motivation player"
              >
                <Text style={styles.linkText}>Open player</Text>
              </Pressable>

              <Text style={[styles.sectionTitle, { marginTop: spacing.l }]}>Clips</Text>
            </View>
          }
          ListEmptyComponent={<Text style={styles.empty}>No clips yet. Paste a URL above.</Text>}
          renderItem={({ item, index }) => (
            <View style={styles.card}>
              {editingId === item.id ? (
                <TextInput
                  style={styles.input}
                  value={editTitle}
                  onChangeText={setEditTitle}
                  onBlur={() => void saveRename(item.id)}
                  onSubmitEditing={() => void saveRename(item.id)}
                  autoFocus
                />
              ) : (
                <Pressable onPress={() => startRename(item)} onLongPress={() => startRename(item)}>
                  <Text style={styles.clipTitle}>{item.title}</Text>
                </Pressable>
              )}
              <Text style={styles.meta}>
                {item.durationSec > 0 ? `${item.durationSec}s` : '—'}
                {item.sourceUrl ? ` · ${item.sourceUrl.slice(0, 42)}` : ''}
              </Text>
              <View style={styles.row}>
                <View style={styles.rowLeft}>
                  <Text style={styles.meta}>Enabled</Text>
                  <Switch
                    value={item.enabled !== false}
                    onValueChange={() => void toggleEnabled(item)}
                    trackColor={{ false: colors.border, true: colors.primary }}
                    thumbColor={colors.surface}
                  />
                </View>
                <Pressable onPress={() => void move(index, -1)} hitSlop={8} accessibilityLabel="Move up">
                  <Text style={styles.ghost}>Up</Text>
                </Pressable>
                <Pressable onPress={() => void move(index, 1)} hitSlop={8} accessibilityLabel="Move down">
                  <Text style={styles.ghost}>Down</Text>
                </Pressable>
                <Pressable onPress={() => startRename(item)} hitSlop={8}>
                  <Text style={styles.ghost}>Rename</Text>
                </Pressable>
                <Pressable onPress={() => onDelete(item)} hitSlop={8}>
                  <Text style={styles.danger}>Delete</Text>
                </Pressable>
              </View>
            </View>
          )}
        />
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  list: { padding: spacing.m, paddingBottom: spacing.xl },
  header: { marginBottom: spacing.m, gap: spacing.s },
  sectionTitle: {
    fontSize: typography.fontSize.title,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
    marginBottom: spacing.xs,
  },
  input: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    color: colors.textPrimary,
    borderWidth: 1,
    borderColor: colors.border,
  },
  primaryBtn: {
    backgroundColor: colors.primary,
    borderRadius: borderRadius.medium,
    paddingVertical: spacing.m,
    alignItems: 'center',
    marginTop: spacing.s,
  },
  disabled: { opacity: 0.6 },
  primaryText: {
    fontSize: typography.fontSize.body,
    color: colors.onPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  error: {
    fontSize: typography.fontSize.caption,
    color: colors.error,
    marginTop: spacing.xs,
  },
  settingRow: {
    flexDirection: 'row',
    alignItems: 'center',
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    gap: spacing.m,
  },
  settingCopy: { flex: 1 },
  settingLabel: {
    fontSize: typography.fontSize.body,
    color: colors.textPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  settingDesc: {
    fontSize: typography.fontSize.caption,
    color: colors.textSecondary,
    marginTop: 4,
  },
  linkBtn: { paddingVertical: spacing.s },
  linkText: {
    fontSize: typography.fontSize.body,
    color: colors.primary,
    fontWeight: typography.fontWeight.semibold,
  },
  empty: {
    fontSize: typography.fontSize.body,
    color: colors.textSecondary,
    textAlign: 'center',
    marginTop: spacing.l,
  },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    marginBottom: spacing.s,
    gap: spacing.xs,
  },
  clipTitle: {
    fontSize: typography.fontSize.body,
    color: colors.textPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  meta: { fontSize: typography.fontSize.caption, color: colors.textSecondary },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.m, marginTop: spacing.s, flexWrap: 'wrap' },
  rowLeft: { flexDirection: 'row', alignItems: 'center', gap: spacing.s, flex: 1 },
  ghost: { fontSize: typography.fontSize.caption, color: colors.textPrimary },
  danger: { fontSize: typography.fontSize.caption, color: colors.error },
});
