import { View, Text, StyleSheet, TouchableOpacity, Alert } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import type { MoneyCategory, WalletSpend } from '../../types';

interface TransactionListProps {
  spends: WalletSpend[];
  categories: MoneyCategory[];
  onRecategorise: (spend: WalletSpend) => void;
  onEdit: (spend: WalletSpend) => void;
  onDelete: (spend: WalletSpend) => void;
}

export function TransactionList({ spends, categories, onRecategorise, onEdit, onDelete }: TransactionListProps) {
  const names = new Map(categories.map((category) => [category.id, category.name]));

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Transactions</Text>
      {spends.length === 0 ? (
        <Text style={styles.empty}>No spends this month yet.</Text>
      ) : (
        spends.map((spend) => (
          <View key={spend.id} style={styles.card}>
            <View style={styles.row}>
              <View style={styles.copy}>
                <Text style={styles.merchant}>{spend.merchant}</Text>
                <Text style={styles.meta}>
                  {spend.date} · {spend.categoryId ? names.get(spend.categoryId) ?? 'Category' : 'Uncategorised'}
                  {spend.note ? ` · ${spend.note}` : ''}
                </Text>
              </View>
              <Text style={styles.amount}>{formatMoney(spend.amount, spend.currency || 'EUR')}</Text>
            </View>
            <View style={styles.actions}>
              <TouchableOpacity onPress={() => onEdit(spend)}>
                <Text style={styles.action}>Edit</Text>
              </TouchableOpacity>
              <TouchableOpacity onPress={() => onRecategorise(spend)}>
                <Text style={styles.action}>Category</Text>
              </TouchableOpacity>
              <TouchableOpacity
                onPress={() =>
                  Alert.alert('Delete spend', `Remove ${spend.merchant}?`, [
                    { text: 'Cancel', style: 'cancel' },
                    { text: 'Delete', style: 'destructive', onPress: () => onDelete(spend) },
                  ])
                }
              >
                <Text style={[styles.action, styles.delete]}>Delete</Text>
              </TouchableOpacity>
            </View>
          </View>
        ))
      )}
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
  empty: {
    color: colors.textSecondary,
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
  copy: {
    flex: 1,
  },
  merchant: {
    color: colors.textPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  meta: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginTop: spacing.xs,
  },
  amount: {
    color: colors.danger,
    fontWeight: typography.fontWeight.semibold,
  },
  actions: {
    flexDirection: 'row',
    gap: spacing.l,
    marginTop: spacing.s,
  },
  action: {
    color: colors.primary,
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.medium,
  },
  delete: {
    color: colors.danger,
  },
});
