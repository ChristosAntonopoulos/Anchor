import { View, Text, StyleSheet, ScrollView, TouchableOpacity, ActivityIndicator } from 'react-native';
import { useEffect, useState } from 'react';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { AppIcon } from '../../../components/icons/AppIcon';
import { colors, gradients, spacing, typography, borderRadius } from '../../../constants/designTokens';
import { getNote } from '../../../services/notesApi';
import type { Note } from '../../../types/notes';

function sourceLabel(source: string): string {
  if (source === 'nightly-ritual') return 'Night ritual';
  if (source === 'voice') return 'Voice';
  if (source === 'manual') return 'Manual';
  return source;
}

export default function NoteDetailScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const router = useRouter();
  const [note, setNote] = useState<Note | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      if (!id) return;
      try {
        setLoading(true);
        setError(null);
        const data = await getNote(id);
        if (!cancelled) setNote(data);
      } catch (e) {
        if (!cancelled) setError(e instanceof Error ? e.message : 'Failed to load note');
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [id]);

  if (loading) {
    return (
      <LinearGradient
        colors={gradients.background.colors}
        start={gradients.background.start}
        end={gradients.background.end}
        style={styles.container}
      >
        <SafeAreaView style={styles.container}>
          <View style={styles.center}>
            <ActivityIndicator size="large" color={colors.primary} />
          </View>
        </SafeAreaView>
      </LinearGradient>
    );
  }

  if (!note || error) {
    return (
      <LinearGradient
        colors={gradients.background.colors}
        start={gradients.background.start}
        end={gradients.background.end}
        style={styles.container}
      >
        <SafeAreaView style={styles.container}>
          <View style={styles.center}>
            <Text style={styles.error}>{error || 'Note not found'}</Text>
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
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <ScrollView contentContainerStyle={styles.content}>
          <Text style={styles.meta}>
            {note.localDate} · {sourceLabel(note.source)}
          </Text>
          <Text style={styles.body}>{note.text}</Text>

          {note.tags?.length ? (
            <View style={styles.tags}>
              {note.tags.map((tag) => (
                <Text key={tag} style={styles.tag}>
                  {tag}
                </Text>
              ))}
            </View>
          ) : null}

          {note.linkedTaskId ? (
            <TouchableOpacity
              style={styles.taskLink}
              onPress={() => router.push('/(tabs)/tasks' as any)}
              accessibilityRole="button"
              accessibilityLabel="Open linked task"
            >
              <AppIcon name="checkmark-circle-outline" size={18} color={colors.primary} />
              <View style={styles.taskLinkText}>
                <Text style={styles.taskLinkTitle}>Linked task</Text>
                <Text style={styles.taskLinkId} numberOfLines={1}>
                  {note.linkedTaskId}
                </Text>
              </View>
              <AppIcon name="chevron-forward" size={16} color={colors.textMuted} />
            </TouchableOpacity>
          ) : null}
        </ScrollView>
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  center: { flex: 1, justifyContent: 'center', alignItems: 'center', padding: spacing.l },
  content: { padding: spacing.m, paddingBottom: spacing.xl },
  meta: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.m,
  },
  body: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    lineHeight: 24,
  },
  tags: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.xs, marginTop: spacing.m },
  tag: {
    backgroundColor: colors.surface,
    color: colors.textSecondary,
    paddingHorizontal: spacing.s,
    paddingVertical: 4,
    borderRadius: borderRadius.small,
    fontSize: typography.fontSize.caption,
    overflow: 'hidden',
  },
  taskLink: {
    marginTop: spacing.l,
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.s,
  },
  taskLinkText: { flex: 1 },
  taskLinkTitle: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.medium,
  },
  taskLinkId: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginTop: 2,
  },
  error: { color: colors.textSecondary, fontSize: typography.fontSize.body },
});
