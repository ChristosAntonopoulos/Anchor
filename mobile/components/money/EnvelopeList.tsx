import { View, Text, StyleSheet, TouchableOpacity } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import type { EnvelopeCategory } from '../../types';

interface EnvelopeListProps {
  envelopes: EnvelopeCategory[];
  onPress: (envelope: EnvelopeCategory) => void;
}

export function EnvelopeList({ envelopes, onPress }: EnvelopeListProps) {
  return (
    <View style={styles.container}>
      <Text style={styles.title}>Envelopes</Text>
      {envelopes.map((envelope) => {
        const budget = Math.max(envelope.leftoverIn + envelope.assigned, 0);
        const ratio = budget > 0 ? Math.min(envelope.spent / budget, 1) : envelope.spent > 0 ? 1 : 0;
        const negative = envelope.available < 0;
        return (
          <TouchableOpacity key={envelope.categoryId} style={styles.card} onPress={() => onPress(envelope)}>
            <View style={styles.row}>
              <Text style={styles.name}>{envelope.name}</Text>
              <Text style={[styles.available, negative && styles.negative]}>
                {formatMoney(envelope.available)}
              </Text>
            </View>
            <View style={styles.track}>
              <View
                style={[
                  styles.fill,
                  {
                    width: `${Math.round(ratio * 100)}%`,
                    backgroundColor: negative ? colors.danger : envelope.color,
                  },
                ]}
              />
            </View>
            <Text style={styles.meta}>
              Assigned {formatMoney(envelope.assigned)} · Spent {formatMoney(envelope.spent)}
            </Text>
          </TouchableOpacity>
        );
      })}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    paddingHorizontal: spacing.l,
    marginBottom: spacing.l,
  },
  title: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
    marginBottom: spacing.m,
  },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    borderWidth: 1,
    borderColor: colors.border,
    padding: spacing.m,
    marginBottom: spacing.s,
  },
  row: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    marginBottom: spacing.s,
  },
  name: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.medium,
  },
  available: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  negative: {
    color: colors.danger,
  },
  track: {
    height: 8,
    borderRadius: 4,
    backgroundColor: colors.surfaceRaised,
    overflow: 'hidden',
  },
  fill: {
    height: 8,
    borderRadius: 4,
  },
  meta: {
    marginTop: spacing.xs,
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
  },
});
