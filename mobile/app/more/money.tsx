import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  ActivityIndicator,
  RefreshControl,
  TouchableOpacity,
  Alert,
  Modal,
  TextInput,
} from 'react-native';
import { useCallback, useMemo, useState } from 'react';
import { useFocusEffect, useRouter, useSegments } from 'expo-router';
import { SafeAreaView, useSafeAreaInsets } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import { orderedCategoryIds, useMoneyStore } from '../../store/useMoneyStore';
import { useNotificationStore } from '../../store/useNotificationStore';
import { MoneyHeaderCard } from '../../components/money/MoneyHeaderCard';
import { UncategorisedInbox } from '../../components/money/UncategorisedInbox';
import { EnvelopeList } from '../../components/money/EnvelopeList';
import { EnvelopeEditor } from '../../components/money/EnvelopeEditor';
import { SpendDonut } from '../../components/money/SpendDonut';
import { TransactionList } from '../../components/money/TransactionList';
import { QuickAddExpense } from '../../components/money/QuickAddExpense';
import { CategoryChips } from '../../components/money/CategoryChips';
import { AddIncomeButton } from '../../components/money/AddIncomeButton';
import { WalletCaptureBanner } from '../../components/money/WalletCaptureBanner';
import { ErrorBanner } from '../../components/shared/ErrorBanner';
import type { EnvelopeCategory, WalletSpend } from '../../types';

export default function MoneyScreen() {
  const router = useRouter();
  const segments = useSegments();
  const insets = useSafeAreaInsets();
  const inTabs = segments[0] === '(tabs)';
  const fabBottom = inTabs ? 56 + Math.max(insets.bottom, 8) + 22 : spacing.l;
  const {
    envelopes,
    loading,
    error,
    fetchMoneySummary,
    createIncome,
    ingestWalletNotifications,
    categoriseSpend,
    updateSpend,
    deleteSpend,
    createManualExpense,
    assignEnvelope,
    moveEnvelope,
  } = useMoneyStore();
  const listenerOn = useNotificationStore((s) => s.isEnabled);
  const checkStatus = useNotificationStore((s) => s.checkStatus);
  const [refreshing, setRefreshing] = useState(false);
  const [adding, setAdding] = useState(false);
  const [editing, setEditing] = useState<EnvelopeCategory | null>(null);
  const [recategorising, setRecategorising] = useState<WalletSpend | null>(null);
  const [editingSpend, setEditingSpend] = useState<WalletSpend | null>(null);
  const [editAmount, setEditAmount] = useState('');
  const [editNote, setEditNote] = useState('');
  const [editMerchant, setEditMerchant] = useState('');

  const refresh = useCallback(async () => {
    await checkStatus();
    await ingestWalletNotifications();
    await fetchMoneySummary();
  }, [checkStatus, fetchMoneySummary, ingestWalletNotifications]);

  useFocusEffect(
    useCallback(() => {
      void refresh();
    }, [refresh])
  );

  const onRefresh = async () => {
    setRefreshing(true);
    await refresh();
    setRefreshing(false);
  };

  const orderedIds = useMemo(() => orderedCategoryIds(envelopes), [envelopes]);
  const categoryName = (id: string) => envelopes?.categories.find((category) => category.id === id)?.name ?? 'Expense';

  const askApplyToMerchant = (spend: WalletSpend, categoryId: string) => {
    Alert.alert(
      'Apply to this shop?',
      `Use this category for every ${spend.merchant} spend, including future ones?`,
      [
        { text: 'Just this one', onPress: () => void categoriseSpend(spend.id, categoryId, false) },
        { text: 'All from this shop', onPress: () => void categoriseSpend(spend.id, categoryId, true) },
        { text: 'Cancel', style: 'cancel' },
      ]
    );
  };

  if (loading && !envelopes) {
    return (
      <LinearGradient colors={gradients.background.colors} start={gradients.background.start} end={gradients.background.end} style={styles.container}>
        <SafeAreaView style={styles.container}>
          <View style={styles.loadingContainer}>
            <ActivityIndicator size="large" color={colors.primary} />
          </View>
        </SafeAreaView>
      </LinearGradient>
    );
  }

  return (
    <LinearGradient colors={gradients.background.colors} start={gradients.background.start} end={gradients.background.end} style={styles.container}>
      <SafeAreaView style={styles.container} edges={inTabs ? [] : ['top']}>
        <ScrollView
          style={styles.scrollView}
          contentContainerStyle={styles.scrollContent}
          showsVerticalScrollIndicator={false}
          refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} tintColor={colors.primary} />}
        >
          {error ? <ErrorBanner message={error} onRetry={() => void refresh()} /> : null}
          <WalletCaptureBanner listenerOn={listenerOn} />
          {envelopes ? (
            <>
              <MoneyHeaderCard month={envelopes.month} toAssign={envelopes.toAssign} totalSpent={envelopes.totalSpent} />
              <UncategorisedInbox
                spends={envelopes.uncategorised}
                categories={envelopes.categories}
                orderedIds={orderedIds}
                onCategorise={(spendId, categoryId) => void categoriseSpend(spendId, categoryId, true)}
              />
              <EnvelopeList envelopes={envelopes.envelopes} onPress={setEditing} />
              <SpendDonut envelopes={envelopes.envelopes} />
              <TransactionList
                spends={envelopes.spends}
                categories={envelopes.categories}
                onRecategorise={setRecategorising}
                onEdit={(spend) => {
                  setEditingSpend(spend);
                  setEditAmount(String(spend.amount));
                  setEditNote(spend.note ?? '');
                  setEditMerchant(spend.merchant);
                }}
                onDelete={(spend) => void deleteSpend(spend.id)}
              />
              <TouchableOpacity style={styles.rulesLink} onPress={() => router.push('/more/money-rules')}>
                <Text style={styles.rulesText}>Merchant rules</Text>
              </TouchableOpacity>
            </>
          ) : (
            <View style={styles.emptyContainer}>
              <Text style={styles.emptyText}>No income logged yet. That's okay. Keep building.</Text>
            </View>
          )}
          <AddIncomeButton onAddIncome={(date, source, amount) => createIncome({ date, source, amount })} />
        </ScrollView>
        <TouchableOpacity style={[styles.fab, { bottom: fabBottom }]} onPress={() => setAdding(true)}>
          <Text style={styles.fabText}>+</Text>
        </TouchableOpacity>
      </SafeAreaView>

      <QuickAddExpense
        visible={adding}
        categories={envelopes?.categories ?? []}
        orderedIds={orderedIds}
        onClose={() => setAdding(false)}
        onSave={(amount, categoryId, note) => {
          setAdding(false);
          void createManualExpense({
            merchant: note?.trim() || categoryName(categoryId),
            amount,
            categoryId,
            note,
          });
        }}
      />

      {editing ? (
        <EnvelopeEditor
          key={editing.categoryId}
          envelope={editing}
          others={envelopes?.envelopes ?? []}
          onClose={() => setEditing(null)}
          onAssign={(categoryId, amount) => void assignEnvelope(categoryId, amount)}
          onMove={(from, to, amount) => void moveEnvelope(from, to, amount)}
        />
      ) : null}

      <Modal visible={Boolean(editingSpend)} animationType="slide" transparent onRequestClose={() => setEditingSpend(null)}>
        <View style={styles.modalBackdrop}>
          <View style={styles.modalSheet}>
            <Text style={styles.modalTitle}>Edit spend</Text>
            <TextInput value={editMerchant} onChangeText={setEditMerchant} style={styles.input} placeholder="Merchant" placeholderTextColor={colors.textMuted} />
            <TextInput value={editAmount} onChangeText={setEditAmount} style={styles.input} keyboardType="decimal-pad" placeholder="Amount" placeholderTextColor={colors.textMuted} />
            <TextInput value={editNote} onChangeText={setEditNote} style={styles.input} placeholder="Note" placeholderTextColor={colors.textMuted} />
            <TouchableOpacity
              onPress={() => {
                const spend = editingSpend;
                const amount = Number.parseFloat(editAmount);
                setEditingSpend(null);
                if (spend && amount > 0) {
                  void updateSpend(spend.id, { merchant: editMerchant, amount, note: editNote });
                }
              }}
            >
              <Text style={styles.rulesText}>Save</Text>
            </TouchableOpacity>
            <TouchableOpacity onPress={() => setEditingSpend(null)}>
              <Text style={styles.rulesText}>Cancel</Text>
            </TouchableOpacity>
          </View>
        </View>
      </Modal>

      <Modal visible={Boolean(recategorising)} animationType="slide" transparent onRequestClose={() => setRecategorising(null)}>
        <View style={styles.modalBackdrop}>
          <View style={styles.modalSheet}>
            <Text style={styles.modalTitle}>Change category</Text>
            <CategoryChips
              categories={envelopes?.categories ?? []}
              orderedIds={orderedIds}
              large
              selectedId={recategorising?.categoryId}
              onPick={(categoryId) => {
                const spend = recategorising;
                setRecategorising(null);
                if (spend) {
                  askApplyToMerchant(spend, categoryId);
                }
              }}
            />
            <TouchableOpacity onPress={() => setRecategorising(null)}>
              <Text style={styles.rulesText}>Cancel</Text>
            </TouchableOpacity>
          </View>
        </View>
      </Modal>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  scrollView: { flex: 1 },
  scrollContent: { paddingBottom: 120 },
  loadingContainer: { flex: 1, justifyContent: 'center', alignItems: 'center' },
  emptyContainer: { padding: 24, alignItems: 'center' },
  emptyText: { fontSize: 16, color: colors.textSecondary, textAlign: 'center' },
  rulesLink: { paddingHorizontal: spacing.l, marginBottom: spacing.m },
  rulesText: { color: colors.primary, fontSize: typography.fontSize.body },
  fab: {
    position: 'absolute',
    right: spacing.l,
    bottom: spacing.l,
    width: 56,
    height: 56,
    borderRadius: 28,
    backgroundColor: colors.primary,
    alignItems: 'center',
    justifyContent: 'center',
  },
  fabText: {
    color: colors.onPrimary,
    fontSize: 32,
    lineHeight: 34,
    fontWeight: typography.fontWeight.semibold,
  },
  modalBackdrop: {
    flex: 1,
    justifyContent: 'flex-end',
    backgroundColor: 'rgba(0,0,0,0.45)',
  },
  modalSheet: {
    backgroundColor: colors.background,
    padding: spacing.l,
    borderTopLeftRadius: borderRadius.large,
    borderTopRightRadius: borderRadius.large,
    gap: spacing.m,
  },
  modalTitle: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.medium,
    color: colors.textPrimary,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
  },
});
