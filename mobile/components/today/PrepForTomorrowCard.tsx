import { useCallback, useEffect, useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, spacing, typography, borderRadius } from '../../constants/designTokens';
import { PrepChecklist } from '../prep/PrepChecklist';
import { listPrepItems, patchPrepItem, type PrepItem } from '../../services/prepItemsApi';
import { getRuntimeTrigger } from '../../utils/routineRuntime';

function isEveningWindow(now = new Date()): boolean {
  const trigger = getRuntimeTrigger('night');
  const minutes = now.getHours() * 60 + now.getMinutes();
  return minutes >= trigger.hour * 60 + trigger.minute;
}

export function PrepForTomorrowCard() {
  const [visible, setVisible] = useState(isEveningWindow());
  const [items, setItems] = useState<PrepItem[]>([]);
  const [allChecked, setAllChecked] = useState(false);

  const load = useCallback(async () => {
    if (!isEveningWindow()) {
      setVisible(false);
      return;
    }
    setVisible(true);
    try {
      const list = await listPrepItems();
      setItems(list.items);
      setAllChecked(list.allChecked);
    } catch {
      setItems([]);
    }
  }, []);

  useEffect(() => {
    void load();
    const id = setInterval(() => {
      setVisible(isEveningWindow());
      void load();
    }, 60_000);
    return () => clearInterval(id);
  }, [load]);

  if (!visible) return null;

  const onToggle = async (item: PrepItem) => {
    try {
      await patchPrepItem(item.id, { checked: !item.checked });
      const list = await listPrepItems();
      setItems(list.items);
      setAllChecked(list.allChecked);
    } catch {
      // ignore
    }
  };

  return (
    <LinearGradient colors={[colors.surface, colors.surface]} style={styles.card}>
      <View style={styles.header}>
        <Text style={styles.title}>Prep for tomorrow</Text>
        <Text style={styles.meta}>{allChecked ? 'Ready' : 'Tick what you can'}</Text>
      </View>
      <PrepChecklist items={items} onToggle={(item) => void onToggle(item)} compact />
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  card: {
    borderRadius: borderRadius.large,
    padding: spacing.m,
    gap: spacing.s,
  },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'baseline',
    marginBottom: 4,
  },
  title: {
    color: colors.textPrimary,
    fontSize: 17,
    fontWeight: typography.fontWeight.semibold,
  },
  meta: {
    color: colors.textMuted,
    fontSize: 13,
  },
});
