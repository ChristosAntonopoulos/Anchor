import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import { uncategorisedMerchantCount } from '../../utils/merchantNormalizer';
import type { EnvelopeMonth } from '../../types';

interface HomeMoneyCardProps {
  envelopes: EnvelopeMonth | null;
}

export function HomeMoneyCard({ envelopes }: HomeMoneyCardProps) {
  const router = useRouter();
  const merchantCount = uncategorisedMerchantCount(envelopes?.uncategorised);
  const toAssign = envelopes?.toAssign ?? 0;
  const assignColor = toAssign < 0 ? colors.danger : colors.primary;
  const inboxLabel =
    merchantCount === 0
      ? 'Inbox is clear'
      : merchantCount === 1
        ? '1 shop to file'
        : `${merchantCount} shops to file`;

  return (
    <Pressable
      onPress={() => router.push('/(tabs)/money')}
      style={styles.card}
      accessibilityRole="button"
      accessibilityLabel={`Money. ${formatMoney(toAssign)} to assign. ${formatMoney(envelopes?.totalSpent ?? 0)} spent. ${inboxLabel}.`}
    >
      <Text style={styles.kicker}>This month</Text>
      <Text style={styles.title}>Money</Text>
      <View style={styles.row}>
        <View style={styles.metric}>
          <Text style={styles.label}>To assign</Text>
          <Text style={[styles.value, { color: assignColor }]}>{formatMoney(toAssign)}</Text>
        </View>
        <View style={styles.metric}>
          <Text style={styles.label}>Spent</Text>
          <Text style={styles.value}>{formatMoney(envelopes?.totalSpent ?? 0)}</Text>
        </View>
      </View>
      <Text style={[styles.inbox, merchantCount > 0 && styles.inboxAttention]}>{inboxLabel}</Text>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  card: {
    marginHorizontal: spacing.m,
    marginBottom: spacing.m,
    padding: spacing.m,
    borderRadius: borderRadius.large,
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
  },
  kicker: {
    color: colors.textMuted,
    fontSize: 12,
    fontWeight: '700',
    letterSpacing: 0.6,
    textTransform: 'uppercase',
  },
  title: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.title,
    fontWeight: typography.fontWeight.semibold,
    marginTop: 2,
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
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  inbox: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginTop: spacing.s,
  },
  inboxAttention: {
    color: colors.warning,
  },
});
