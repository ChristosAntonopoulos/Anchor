import { Pressable, StyleSheet, Text, View } from 'react-native';
import { colors, spacing, typography } from '../../constants/designTokens';
import type { PrepItem } from '../../services/prepItemsApi';

type Props = {
  items: PrepItem[];
  onToggle: (item: PrepItem) => void;
  compact?: boolean;
};

export function PrepChecklist({ items, onToggle, compact }: Props) {
  const enabled = items.filter((i) => i.enabled);
  return (
    <View style={[styles.wrap, compact ? styles.wrapCompact : null]}>
      {enabled.map((item) => (
        <Pressable
          key={item.id}
          onPress={() => onToggle(item)}
          style={[styles.row, item.checked ? styles.rowDone : null]}
          accessibilityRole="checkbox"
          accessibilityState={{ checked: item.checked }}
        >
          <View style={[styles.box, item.checked ? styles.boxOn : null]}>
            {item.checked ? <Text style={styles.tick}>✓</Text> : null}
          </View>
          <Text style={[styles.title, item.checked ? styles.titleDone : null]}>{item.title}</Text>
        </Pressable>
      ))}
      {enabled.length === 0 ? (
        <Text style={styles.empty}>No prep items yet. Add some in Settings.</Text>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: {
    width: '100%',
    gap: spacing.s,
  },
  wrapCompact: {
    gap: 6,
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.m,
    paddingVertical: spacing.s,
    paddingHorizontal: spacing.m,
    borderRadius: 12,
    borderWidth: 1,
    borderColor: 'rgba(255,255,255,0.12)',
  },
  rowDone: {
    borderColor: 'rgba(255,255,255,0.28)',
    backgroundColor: 'rgba(255,255,255,0.06)',
  },
  box: {
    width: 24,
    height: 24,
    borderRadius: 6,
    borderWidth: 1.5,
    borderColor: 'rgba(255,255,255,0.35)',
    alignItems: 'center',
    justifyContent: 'center',
  },
  boxOn: {
    backgroundColor: colors.primary,
    borderColor: colors.primary,
  },
  tick: {
    color: colors.onPrimary,
    fontSize: 14,
    fontWeight: typography.fontWeight.semibold,
  },
  title: {
    flex: 1,
    color: colors.textPrimary,
    fontSize: 17,
    lineHeight: 24,
  },
  titleDone: {
    color: colors.textSecondary,
  },
  empty: {
    color: colors.textMuted,
    fontSize: 15,
    textAlign: 'center',
  },
});
