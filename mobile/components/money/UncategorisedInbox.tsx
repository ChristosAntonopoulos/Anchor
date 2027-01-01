import { View, Text, StyleSheet } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import { groupUncategorisedByMerchant } from '../../utils/merchantNormalizer';
import { CategoryChips } from './CategoryChips';
import type { MoneyCategory, WalletSpend } from '../../types';

interface UncategorisedInboxProps {
  spends: WalletSpend[];
  categories: MoneyCategory[];
  orderedIds: string[];
  onCategorise: (spendId: string, categoryId: string) => void;
}

export function UncategorisedInbox({ spends, categories, orderedIds, onCategorise }: UncategorisedInboxProps) {
  const groups = groupUncategorisedByMerchant(spends);
  if (groups.length === 0) {
    return null;
  }

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Uncategorised</Text>
      <Text style={styles.hint}>Each shop is listed once. Tap a category to file every spend from that shop and remember it.</Text>
      {groups.map((group) => (
        <View key={group.key} style={styles.card}>
          <View style={styles.row}>
            <Text style={styles.merchant}>{group.merchant}</Text>
            <Text style={styles.amount}>{formatMoney(group.total, group.currency)}</Text>
          </View>
          <Text style={styles.meta}>
            {group.count === 1 ? group.latestDate : `${group.count} spends · latest ${group.latestDate}`}
          </Text>
          <CategoryChips
            categories={categories}
            orderedIds={orderedIds}
            large
            onPick={(categoryId) => onCategorise(group.spendId, categoryId)}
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
  meta: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.s,
    marginTop: spacing.xs,
  },
});
