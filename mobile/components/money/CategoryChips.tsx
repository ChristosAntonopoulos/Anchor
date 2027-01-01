import { ScrollView, TouchableOpacity, Text, StyleSheet, View } from 'react-native';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import type { MoneyCategory } from '../../types';

interface CategoryChipsProps {
  categories: MoneyCategory[];
  orderedIds?: string[];
  selectedId?: string | null;
  large?: boolean;
  onPick: (categoryId: string) => void;
}

export function CategoryChips({ categories, orderedIds, selectedId, large, onPick }: CategoryChipsProps) {
  const byId = new Map(categories.map((category) => [category.id, category]));
  const ids = orderedIds?.length ? orderedIds : categories.map((category) => category.id);
  const chips = ids.map((id) => byId.get(id)).filter((category): category is MoneyCategory => Boolean(category));

  return (
    <ScrollView
      horizontal
      showsHorizontalScrollIndicator={false}
      contentContainerStyle={styles.row}
    >
      {chips.map((category) => {
        const selected = category.id === selectedId;
        return (
          <TouchableOpacity
            key={category.id}
            onPress={() => onPick(category.id)}
            style={[
              styles.chip,
              large && styles.chipLarge,
              { borderColor: category.color },
              selected && { backgroundColor: category.color },
            ]}
          >
            <View style={[styles.dot, { backgroundColor: category.color }]} />
            <Text style={[styles.label, large && styles.labelLarge, selected && styles.labelSelected]}>
              {category.name}
            </Text>
          </TouchableOpacity>
        );
      })}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  row: {
    gap: spacing.s,
    paddingVertical: spacing.xs,
  },
  chip: {
    flexDirection: 'row',
    alignItems: 'center',
    borderWidth: 1,
    borderRadius: borderRadius.round,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    backgroundColor: colors.surfaceRaised,
    gap: spacing.xs,
  },
  chipLarge: {
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.m,
  },
  dot: {
    width: 8,
    height: 8,
    borderRadius: 4,
  },
  label: {
    color: colors.textPrimary,
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.medium,
  },
  labelLarge: {
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
  },
  labelSelected: {
    color: colors.onPrimary,
  },
});
