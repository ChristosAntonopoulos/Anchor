import { useCallback, useEffect, useState } from 'react';
import {
  View,
  Text,
  StyleSheet,
  FlatList,
  TextInput,
  Pressable,
  Switch,
  ActivityIndicator,
  Alert,
  RefreshControl,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import {
  createPrepItem,
  deletePrepItem,
  listPrepItems,
  patchPrepItem,
  reorderPrepItems,
  type PrepItem,
} from '../../services/prepItemsApi';

export default function PrepItemsManagerScreen() {
  const [items, setItems] = useState<PrepItem[]>([]);
  const [title, setTitle] = useState('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editTitle, setEditTitle] = useState('');

  const load = useCallback(async () => {
    try {
      setError(null);
      const list = await listPrepItems();
      setItems(list.items);
    } catch {
      setError('Could not load prep items.');
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const onAdd = async () => {
    const trimmed = title.trim();
    if (!trimmed) {
      setError('Enter a title first.');
      return;
    }
    try {
      await createPrepItem({ title: trimmed });
      setTitle('');
      await load();
    } catch {
      setError('Could not add item.');
    }
  };

  const move = async (id: string, dir: -1 | 1) => {
    const ids = items.map((i) => i.id);
    const idx = ids.indexOf(id);
    const swap = idx + dir;
    if (idx < 0 || swap < 0 || swap >= ids.length) return;
    const next = [...ids];
    [next[idx], next[swap]] = [next[swap], next[idx]];
    try {
      const list = await reorderPrepItems(next);
      setItems(list.items);
    } catch {
      setError('Could not reorder.');
    }
  };

  if (loading) {
    return (
      <LinearGradient colors={gradients.background.colors} style={styles.root}>
        <SafeAreaView style={styles.center}>
          <ActivityIndicator color={colors.primary} />
        </SafeAreaView>
      </LinearGradient>
    );
  }

  return (
    <LinearGradient colors={gradients.background.colors} style={styles.root}>
      <SafeAreaView style={styles.root} edges={['bottom']}>
        <FlatList
          data={items}
          keyExtractor={(item) => item.id}
          contentContainerStyle={styles.list}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={() => {
                setRefreshing(true);
                void load();
              }}
            />
          }
          ListHeaderComponent={
            <View style={styles.header}>
              <Text style={styles.heading}>Prep for tomorrow</Text>
              <Text style={styles.sub}>Add, rename, reorder, or disable checklist items.</Text>
              {error ? <Text style={styles.error}>{error}</Text> : null}
              <View style={styles.addRow}>
                <TextInput
                  value={title}
                  onChangeText={setTitle}
                  placeholder="New prep item"
                  placeholderTextColor={colors.textMuted}
                  style={styles.input}
                />
                <Pressable onPress={() => void onAdd()} style={styles.addBtn}>
                  <Text style={styles.addBtnText}>Add</Text>
                </Pressable>
              </View>
            </View>
          }
          renderItem={({ item, index }) => (
            <View style={styles.card}>
              {editingId === item.id ? (
                <View style={styles.editRow}>
                  <TextInput
                    value={editTitle}
                    onChangeText={setEditTitle}
                    style={styles.input}
                    autoFocus
                  />
                  <Pressable
                    onPress={async () => {
                      try {
                        await patchPrepItem(item.id, { title: editTitle.trim() || item.title });
                        setEditingId(null);
                        await load();
                      } catch {
                        setError('Could not rename.');
                      }
                    }}
                    style={styles.addBtn}
                  >
                    <Text style={styles.addBtnText}>Save</Text>
                  </Pressable>
                </View>
              ) : (
                <Text style={styles.itemTitle}>{item.title}</Text>
              )}
              <View style={styles.row}>
                <Text style={styles.meta}>Enabled</Text>
                <Switch
                  value={item.enabled}
                  onValueChange={async (v) => {
                    try {
                      await patchPrepItem(item.id, { enabled: v });
                      await load();
                    } catch {
                      setError('Could not update.');
                    }
                  }}
                  trackColor={{ false: colors.border, true: colors.primary }}
                  thumbColor={colors.surface}
                />
              </View>
              <View style={styles.actions}>
                <Pressable onPress={() => void move(item.id, -1)} disabled={index === 0}>
                  <Text style={styles.link}>Up</Text>
                </Pressable>
                <Pressable onPress={() => void move(item.id, 1)} disabled={index === items.length - 1}>
                  <Text style={styles.link}>Down</Text>
                </Pressable>
                <Pressable
                  onPress={() => {
                    setEditingId(item.id);
                    setEditTitle(item.title);
                  }}
                >
                  <Text style={styles.link}>Rename</Text>
                </Pressable>
                <Pressable
                  onPress={() => {
                    Alert.alert('Delete item?', item.title, [
                      { text: 'Cancel', style: 'cancel' },
                      {
                        text: 'Delete',
                        style: 'destructive',
                        onPress: () => {
                          void deletePrepItem(item.id).then(load);
                        },
                      },
                    ]);
                  }}
                >
                  <Text style={styles.danger}>Delete</Text>
                </Pressable>
              </View>
            </View>
          )}
        />
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center' },
  list: { padding: spacing.l, gap: spacing.m, paddingBottom: 48 },
  header: { gap: spacing.s, marginBottom: spacing.m },
  heading: {
    color: colors.textPrimary,
    fontSize: 22,
    fontWeight: typography.fontWeight.semibold,
  },
  sub: { color: colors.textSecondary, fontSize: 15, lineHeight: 22 },
  error: { color: colors.danger, fontSize: 14 },
  addRow: { flexDirection: 'row', gap: spacing.s, marginTop: spacing.s },
  editRow: { flexDirection: 'row', gap: spacing.s, marginBottom: spacing.s },
  input: {
    flex: 1,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: borderRadius.medium,
    paddingHorizontal: spacing.m,
    paddingVertical: 10,
    color: colors.textPrimary,
    backgroundColor: colors.surface,
  },
  addBtn: {
    backgroundColor: colors.primary,
    borderRadius: borderRadius.medium,
    paddingHorizontal: spacing.m,
    justifyContent: 'center',
  },
  addBtnText: {
    color: colors.onPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.large,
    padding: spacing.m,
    gap: spacing.s,
    marginBottom: spacing.m,
  },
  itemTitle: {
    color: colors.textPrimary,
    fontSize: 16,
    fontWeight: typography.fontWeight.semibold,
  },
  row: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
  },
  meta: { color: colors.textSecondary, fontSize: 14 },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.m },
  link: { color: colors.primary, fontSize: 14 },
  danger: { color: colors.danger, fontSize: 14 },
});
