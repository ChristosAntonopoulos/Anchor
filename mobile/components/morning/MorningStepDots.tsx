import { StyleSheet, Text, View } from 'react-native';
import { colors, spacing, typography } from '../../constants/designTokens';

interface Props {
  index: number;
  total: number;
  label: string;
}

export function MorningStepDots({ index, total, label }: Props) {
  const count = Math.max(1, total);
  const active = Math.max(1, Math.min(index, count));
  return (
    <View style={styles.row}>
      <View style={styles.dots}>
        {Array.from({ length: count }, (_, i) => (
          <View key={i} style={[styles.dot, i < active ? styles.dotDone : null, i === active - 1 ? styles.dotActive : null]} />
        ))}
      </View>
      <Text style={styles.label}>{label}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.m,
  },
  dots: {
    flexDirection: 'row',
    gap: 6,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
    backgroundColor: 'rgba(255,255,255,0.18)',
  },
  dotDone: {
    backgroundColor: 'rgba(255,255,255,0.45)',
  },
  dotActive: {
    backgroundColor: colors.primary,
    width: 10,
    height: 10,
    borderRadius: 5,
  },
  label: {
    color: colors.textMuted,
    fontSize: 13,
    fontWeight: typography.fontWeight.semibold,
    letterSpacing: 0.5,
  },
});
