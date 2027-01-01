import { Modal, View, Text, StyleSheet, TouchableOpacity, TextInput } from 'react-native';
import { useMemo, useState } from 'react';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import { CategoryChips } from './CategoryChips';
import type { MoneyCategory } from '../../types';

interface QuickAddExpenseProps {
  visible: boolean;
  categories: MoneyCategory[];
  orderedIds: string[];
  onClose: () => void;
  onSave: (amount: number, categoryId: string, note?: string) => void;
}

const KEYS = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '.', '0', '⌫'];

export function QuickAddExpense({ visible, categories, orderedIds, onClose, onSave }: QuickAddExpenseProps) {
  const [digits, setDigits] = useState('');
  const [note, setNote] = useState('');
  const amount = useMemo(() => Number.parseFloat(digits || '0'), [digits]);

  const reset = () => {
    setDigits('');
    setNote('');
  };

  const press = (key: string) => {
    if (key === '⌫') {
      setDigits((value) => value.slice(0, -1));
      return;
    }
    if (key === '.' && digits.includes('.')) {
      return;
    }
    if (digits.includes('.') && digits.split('.')[1]?.length >= 2) {
      return;
    }
    setDigits((value) => (value === '0' && key !== '.' ? key : `${value}${key}`));
  };

  const pick = (categoryId: string) => {
    if (!(amount > 0)) {
      return;
    }
    onSave(amount, categoryId, note.trim() || undefined);
    reset();
  };

  return (
    <Modal visible={visible} animationType="slide" transparent onRequestClose={onClose}>
      <View style={styles.backdrop}>
        <View style={styles.sheet}>
          <View style={styles.header}>
            <Text style={styles.title}>Add expense</Text>
            <TouchableOpacity
              onPress={() => {
                reset();
                onClose();
              }}
            >
              <Text style={styles.close}>Close</Text>
            </TouchableOpacity>
          </View>
          <Text style={styles.amount}>{formatMoney(amount || 0)}</Text>
          <View style={styles.pad}>
            {KEYS.map((key) => (
              <TouchableOpacity key={key} style={styles.key} onPress={() => press(key)}>
                <Text style={styles.keyText}>{key}</Text>
              </TouchableOpacity>
            ))}
          </View>
          <TextInput
            value={note}
            onChangeText={setNote}
            placeholder="Note (optional)"
            placeholderTextColor={colors.textMuted}
            style={styles.note}
          />
          <Text style={styles.hint}>Tap a category to save</Text>
          <CategoryChips categories={categories} orderedIds={orderedIds} large onPick={pick} />
        </View>
      </View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  backdrop: {
    flex: 1,
    justifyContent: 'flex-end',
    backgroundColor: 'rgba(0,0,0,0.45)',
  },
  sheet: {
    backgroundColor: colors.background,
    borderTopLeftRadius: borderRadius.large,
    borderTopRightRadius: borderRadius.large,
    padding: spacing.l,
    paddingBottom: spacing.xl,
  },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
  },
  title: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  close: {
    color: colors.primary,
    fontSize: typography.fontSize.body,
  },
  amount: {
    color: colors.textPrimary,
    fontSize: 36,
    fontWeight: typography.fontWeight.semibold,
    textAlign: 'center',
    marginVertical: spacing.m,
  },
  pad: {
    flexDirection: 'row',
    flexWrap: 'wrap',
  },
  key: {
    width: '33.33%',
    paddingVertical: spacing.m,
    alignItems: 'center',
  },
  keyText: {
    color: colors.textPrimary,
    fontSize: 24,
    fontWeight: typography.fontWeight.medium,
  },
  note: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.medium,
    color: colors.textPrimary,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    marginBottom: spacing.s,
  },
  hint: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.s,
  },
});
