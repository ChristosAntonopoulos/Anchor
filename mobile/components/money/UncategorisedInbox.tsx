import { View, Text, StyleSheet } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import { CategoryChips } from './CategoryChips';
import type { MoneyCategory, WalletSpend } from '../../types';

interface UncategorisedInboxProps {
  spends: WalletSpend[];
  categories: MoneyCategory[];
  orderedIds: string[];
  onCategorise: (spendId: string, categoryId: string) => void;
}

export function UncategorisedInbox({ spends, categories, orderedIds, onCategorise }: UncategorisedInboxProps) {
  if (spends.length === 0) {
    return null;
  }

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Uncategorised</Text>
      <Text style={styles.hint}>Tap a category. Repeats from the same shop fill in automatically.</Text>
      {spends.map((spend) => (
        <View key={spend.id} style={styles.card}>
          <View style={styles.row}>
            <Text style={styles.merchant}>{spend.merchant}</Text>
            <Text style={styles.amount}>{formatMoney(spend.amount, spend.currency || 'EUR')}</Text>
          </View>
          <Text style={styles.date}>{spend.date}</Text>
          <CategoryChips
            categories={categories}
            orderedIds={orderedIds}
            large
            onPick={(categoryId) => onCategorise(spend.id, categoryId)}
          />
        </View>
      ))}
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
    marginBottom: spacing.xs,
  },
  hint: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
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
    gap: spacing.m,
  },
  merchant: {
    flex: 1,
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  amount: {
    color: colors.danger,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  date: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.s,
    marginTop: spacing.xs,
  },
});
