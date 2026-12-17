import {
  View,
  Text,
  StyleSheet,
  FlatList,
  TouchableOpacity,
  ActivityIndicator,
  RefreshControl,
  Switch,
} from 'react-native';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import { useNotesStore } from '../../store/useNotesStore';
import { ErrorBanner } from '../../components/shared/ErrorBanner';
import { groupNotesByDate } from '../../utils/notesList';

function preview(text: string, max = 120): string {
  const t = text.trim().replace(/\s+/g, ' ');
  return t.length <= max ? t : `${t.slice(0, max - 1)}…`;
}

function sourceLabel(source: string): string {
  if (source === 'nightly-ritual') return 'Night';
  if (source === 'voice') return 'Voice';
  if (source === 'manual') return 'Manual';
  return source;
}

export default function NotesScreen() {
  const router = useRouter();
  const { notes, loading, error, nightOnly, fetchNotes, setNightOnly, clearError } = useNotesStore();
  const [refreshing, setRefreshing] = useState(false);

  useEffect(() => {
    void fetchNotes();
  }, [fetchNotes]);

  const onRefresh = useCallback(async () => {
    setRefreshing(true);
    await fetchNotes();
    setRefreshing(false);
  }, [fetchNotes]);

  const byDate = useMemo(() => groupNotesByDate(notes), [notes]);

  if (loading && notes.length === 0 && !error) {
    return (
      <LinearGradient
        colors={gradients.background.colors}
        start={gradients.background.start}
        end={gradients.background.end}
        style={styles.container}
      >
        <SafeAreaView style={styles.container}>
          <View style={styles.loadingContainer}>
            <ActivityIndicator size="large" color={colors.primary} />
          </View>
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
      <SafeAreaView style={styles.container} edges={['top']}>
        {error ? (
          <ErrorBanner message={error} onRetry={() => void fetchNotes()} onDismiss={clearError} />
        ) : null}

        <View style={styles.filterRow}>
          <Text style={styles.filterLabel}>Night notes only</Text>
          <Switch
            value={nightOnly}
            onValueChange={setNightOnly}
            trackColor={{ false: colors.border, true: colors.primary }}
            thumbColor={colors.surface}
          />
        </View>

        <FlatList
          data={byDate}
          keyExtractor={([date]) => date}
          contentContainerStyle={styles.list}
          refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} />}
          ListEmptyComponent={
            <Text style={styles.empty}>
              {nightOnly ? 'No night notes yet.' : 'No notes yet.'}
            </Text>
          }
          renderItem={({ item: [date, items] }) => (
            <View style={styles.dayGroup}>
              <Text style={styles.dayHeader}>{date}</Text>
              {items.map((note) => (
                <TouchableOpacity
                  key={note.id}
                  style={styles.row}
                  onPress={() => router.push(`/more/notes/${note.id}` as any)}
                  accessibilityRole="button"
                  accessibilityLabel={`Note ${date}`}
                >
                  <View style={styles.rowTop}>
                    <Text style={styles.source}>{sourceLabel(note.source)}</Text>
                    {note.linkedTaskId ? <Text style={styles.linkBadge}>Task linked</Text> : null}
                  </View>
                  <Text style={styles.preview} numberOfLines={3}>
                    {preview(note.text)}
                  </Text>
                </TouchableOpacity>
              ))}
            </View>
          )}
        />
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  loadingContainer: { flex: 1, justifyContent: 'center', alignItems: 'center' },
  filterRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
  },
  filterLabel: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.medium,
  },
  list: { paddingHorizontal: spacing.m, paddingBottom: spacing.xl },
  empty: {
    textAlign: 'center',
    color: colors.textSecondary,
    marginTop: spacing.xl,
    fontSize: typography.fontSize.body,
  },
  dayGroup: { marginBottom: spacing.l },
  dayHeader: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.semibold,
    marginBottom: spacing.s,
    textTransform: 'uppercase',
    letterSpacing: 0.6,
  },
  row: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    marginBottom: spacing.s,
  },
  rowTop: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    marginBottom: spacing.xs,
  },
  source: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.medium,
  },
  linkBadge: {
    color: colors.primary,
    fontSize: typography.fontSize.caption,
  },
  preview: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    lineHeight: 22,
  },
});
