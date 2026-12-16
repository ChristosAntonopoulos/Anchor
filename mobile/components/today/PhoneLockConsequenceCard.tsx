import { useCallback, useEffect, useState } from 'react';
import { View, Text, StyleSheet, Pressable } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import type { Consequence } from '../../types/phoneLock';
import { fetchConsequence } from '../../services/phoneLockApi';
import { useRouter } from 'expo-router';

export function PhoneLockConsequenceCard() {
  const [consequence, setConsequence] = useState<Consequence | null>(null);
  const router = useRouter();

  const load = useCallback(async () => {
    try {
      const row = await fetchConsequence();
      setConsequence(row && row.active ? row : null);
    } catch {
      setConsequence(null);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  if (!consequence) return null;

  return (
    <Pressable style={styles.card} onPress={() => router.push('/more/phone-lock')}>
      <Text style={styles.title}>Today’s phone lock price</Text>
      <Text style={styles.body}>{consequence.summary}</Text>
      <Text style={styles.meta}>From missed habits/checklist on {consequence.sourceDate}</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.m,
    padding: spacing.m,
    gap: 6,
    borderLeftWidth: 3,
    borderLeftColor: '#B4533A',
  },
  title: {
    fontSize: 15,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
  },
  body: { fontSize: 14, color: colors.textPrimary, lineHeight: 20 },
  meta: { fontSize: 12, color: colors.textSecondary },
});
