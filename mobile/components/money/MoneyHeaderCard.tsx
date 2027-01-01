import { View, Text, StyleSheet } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';

interface MoneyHeaderCardProps {
  month: string;
  toAssign: number;
  totalSpent: number;
}

export function MoneyHeaderCard({ month, toAssign, totalSpent }: MoneyHeaderCardProps) {
  const assignColor = toAssign < 0 ? colors.danger : colors.primary;
  return (
    <View style={styles.card}>
      <Text style={styles.month}>{month}</Text>
      <View style={styles.row}>
        <View style={styles.metric}>
          <Text style={styles.label}>To assign</Text>
          <Text style={[styles.value, { color: assignColor }]}>{formatMoney(toAssign)}</Text>
        </View>
        <View style={styles.metric}>
          <Text style={styles.label}>Spent</Text>
          <Text style={styles.value}>{formatMoney(totalSpent)}</Text>
        </View>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  card: {
    marginHorizontal: spacing.l,
    marginTop: spacing.m,
    marginBottom: spacing.m,
    padding: spacing.m,
    borderRadius: borderRadius.medium,
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
  },
  month: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.s,
  },
  row: {
    flexDirection: 'row',
    gap: spacing.m,
  },
  metric: {
    flex: 1,
  },
  label: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.xs,
  },
  value: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.title,
    fontWeight: typography.fontWeight.semibold,
  },
});
