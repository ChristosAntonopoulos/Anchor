import { View, Text, StyleSheet, ScrollView, TouchableOpacity, Alert, RefreshControl } from 'react-native';
import { useCallback, useState } from 'react';
import { useFocusEffect } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import { useMoneyStore } from '../../store/useMoneyStore';
import { CategoryChips } from '../../components/money/CategoryChips';
import { ErrorBanner } from '../../components/shared/ErrorBanner';

export default function MoneyRulesScreen() {
  const { rules, envelopes, error, fetchRules, fetchMoneySummary, updateRule, deleteRule } = useMoneyStore();
  const [refreshing, setRefreshing] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    await fetchMoneySummary();
    await fetchRules();
  }, [fetchMoneySummary, fetchRules]);

  useFocusEffect(
    useCallback(() => {
      void refresh();
    }, [refresh])
  );

  return (
    <LinearGradient colors={gradients.background.colors} start={gradients.background.start} end={gradients.background.end} style={styles.container}>
      <SafeAreaView style={styles.container} edges={['top']}>
        <ScrollView
          contentContainerStyle={styles.content}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={async () => {
                setRefreshing(true);
                await refresh();
                setRefreshing(false);
              }}
              tintColor={colors.primary}
            />
          }
        >
          {error ? <ErrorBanner message={error} onRetry={() => void refresh()} /> : null}
          <Text style={styles.hint}>
            A rule files every spend from that shop into one category. Names ignore capitals and trailing store numbers.
          </Text>
          {rules.length === 0 ? (
            <Text style={styles.empty}>No rules yet. Categorise a spend and repeats will follow.</Text>
          ) : (
            rules.map((rule) => (
              <View key={rule.id} style={styles.card}>
                <Text style={styles.pattern}>{rule.pattern}</Text>
                <Text style={styles.category}>{rule.categoryName ?? 'Category'}</Text>
                {editingId === rule.id ? (
                  <CategoryChips
                    categories={envelopes?.categories ?? []}
                    selectedId={rule.categoryId}
                    onPick={(categoryId) => {
                      void updateRule(rule.id, { categoryId });
                      setEditingId(null);
                    }}
                  />
                ) : null}
                <View style={styles.actions}>
                  <TouchableOpacity onPress={() => setEditingId(editingId === rule.id ? null : rule.id)}>
                    <Text style={styles.action}>Change category</Text>
                  </TouchableOpacity>
                  <TouchableOpacity
                    onPress={() =>
                      Alert.alert('Delete rule', `Stop auto-filing ${rule.pattern}?`, [
                        { text: 'Cancel', style: 'cancel' },
                        { text: 'Delete', style: 'destructive', onPress: () => void deleteRule(rule.id) },
                      ])
                    }
                  >
                    <Text style={[styles.action, styles.delete]}>Delete</Text>
                  </TouchableOpacity>
                </View>
              </View>
            ))
          )}
        </ScrollView>
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  content: { padding: spacing.l, paddingBottom: spacing.xl },
  hint: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.m,
  },
  empty: { color: colors.textSecondary, fontSize: typography.fontSize.body },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    borderWidth: 1,
    borderColor: colors.border,
    padding: spacing.m,
    marginBottom: spacing.s,
  },
  pattern: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  category: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginTop: spacing.xs,
    marginBottom: spacing.s,
  },
  actions: { flexDirection: 'row', gap: spacing.l },
  action: { color: colors.primary, fontSize: typography.fontSize.caption },
  delete: { color: colors.danger },
});
