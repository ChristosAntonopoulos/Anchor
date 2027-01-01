import { Modal, View, Text, StyleSheet, TouchableOpacity, TextInput } from 'react-native';
import { useState } from 'react';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { formatMoney } from '../../utils/walletSpend';
import type { EnvelopeCategory } from '../../types';

interface EnvelopeEditorProps {
  envelope: EnvelopeCategory | null;
  others: EnvelopeCategory[];
  onClose: () => void;
  onAssign: (categoryId: string, amount: number) => void;
  onMove: (fromCategoryId: string, toCategoryId: string, amount: number) => void;
}

export function EnvelopeEditor({ envelope, others, onClose, onAssign, onMove }: EnvelopeEditorProps) {
  const [assigned, setAssigned] = useState('');
  const [moveAmount, setMoveAmount] = useState('');
  const [moveTo, setMoveTo] = useState<string | null>(null);

  if (!envelope) {
    return null;
  }

  return (
    <Modal visible animationType="slide" transparent onRequestClose={onClose}>
      <View style={styles.backdrop}>
        <View style={styles.sheet}>
          <Text style={styles.title}>{envelope.name}</Text>
          <Text style={styles.meta}>
            Assigned {formatMoney(envelope.assigned)} · Available {formatMoney(envelope.available)}
          </Text>
          <Text style={styles.label}>Set assigned this month</Text>
          <TextInput
            value={assigned}
            onChangeText={setAssigned}
            keyboardType="decimal-pad"
            placeholder={String(envelope.assigned)}
            placeholderTextColor={colors.textMuted}
            style={styles.input}
          />
          <TouchableOpacity
            style={styles.button}
            onPress={() => {
              const amount = Number.parseFloat(assigned);
              if (!Number.isNaN(amount)) {
                onAssign(envelope.categoryId, amount);
                onClose();
              }
            }}
          >
            <Text style={styles.buttonText}>Assign</Text>
          </TouchableOpacity>
          <Text style={styles.label}>Move to another envelope</Text>
          <TextInput
            value={moveAmount}
            onChangeText={setMoveAmount}
            keyboardType="decimal-pad"
            placeholder="Amount"
            placeholderTextColor={colors.textMuted}
            style={styles.input}
          />
          <View style={styles.wrap}>
            {others
              .filter((item) => item.categoryId !== envelope.categoryId)
              .map((item) => (
                <TouchableOpacity
                  key={item.categoryId}
                  style={[styles.chip, moveTo === item.categoryId && styles.chipOn]}
                  onPress={() => setMoveTo(item.categoryId)}
                >
                  <Text style={styles.chipText}>{item.name}</Text>
                </TouchableOpacity>
              ))}
          </View>
          <TouchableOpacity
            style={styles.button}
            onPress={() => {
              const amount = Number.parseFloat(moveAmount);
              if (moveTo && amount > 0) {
                onMove(envelope.categoryId, moveTo, amount);
                onClose();
              }
            }}
          >
            <Text style={styles.buttonText}>Move</Text>
          </TouchableOpacity>
          <TouchableOpacity onPress={onClose} style={styles.close}>
            <Text style={styles.closeText}>Close</Text>
          </TouchableOpacity>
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
    maxHeight: '88%',
  },
  title: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.title,
    fontWeight: typography.fontWeight.semibold,
  },
  meta: {
    color: colors.textSecondary,
    marginBottom: spacing.m,
  },
  label: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    marginBottom: spacing.xs,
    marginTop: spacing.s,
  },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.medium,
    color: colors.textPrimary,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    marginBottom: spacing.s,
  },
  button: {
    backgroundColor: colors.primary,
    borderRadius: borderRadius.medium,
    paddingVertical: spacing.m,
    alignItems: 'center',
    marginBottom: spacing.s,
  },
  buttonText: {
    color: colors.onPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  wrap: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing.s,
    marginBottom: spacing.s,
  },
  chip: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.round,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
  },
  chipOn: {
    borderColor: colors.primary,
    backgroundColor: colors.primaryContainer,
  },
  chipText: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.caption,
  },
  close: {
    alignItems: 'center',
    paddingVertical: spacing.s,
  },
  closeText: {
    color: colors.primary,
  },
});
