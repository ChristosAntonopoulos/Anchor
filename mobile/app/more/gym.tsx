import {
  View,
  Text,
  StyleSheet,
  FlatList,
  TextInput,
  Pressable,
  ActivityIndicator,
  Alert,
  RefreshControl,
} from 'react-native';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import * as ImagePicker from 'expo-image-picker';
import { colors, gradients, spacing, typography, borderRadius } from '../../constants/designTokens';
import type { GymVideo } from '../../types/gym';
import {
  deleteGymVideo,
  gymUploadErrorMessage,
  listGymVideos,
  patchGymVideo,
  uploadGymVideo,
} from '../../services/gymApi';
import {
  GYM_CATEGORIES,
  GYM_DIFFICULTIES,
  filterGymVideos,
  formatGymDuration,
  formatGymMeta,
  uniqueGymCategories,
} from '../../utils/gymFormat';

type PickedVideo = {
  uri: string;
  fileName: string;
  mimeType: string;
  durationSec: number;
  fileSizeBytes: number;
};

export default function GymLibraryScreen() {
  const router = useRouter();
  const [videos, setVideos] = useState<GymVideo[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [query, setQuery] = useState('');
  const [category, setCategory] = useState<string | null>(null);
  const [showUpload, setShowUpload] = useState(false);
  const [picked, setPicked] = useState<PickedVideo | null>(null);
  const [title, setTitle] = useState('');
  const [uploadCategory, setUploadCategory] = useState('kettlebell');
  const [tags, setTags] = useState('');
  const [difficulty, setDifficulty] = useState('intermediate');
  const [description, setDescription] = useState('');
  const [uploading, setUploading] = useState(false);
  const [progress, setProgress] = useState(0);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editTitle, setEditTitle] = useState('');
  const [editCategory, setEditCategory] = useState('');
  const [editDifficulty, setEditDifficulty] = useState('');
  const [editDescription, setEditDescription] = useState('');

  const load = useCallback(async () => {
    try {
      setError(null);
      setVideos(await listGymVideos());
    } catch {
      setError('Could not load gym videos.');
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const categories = useMemo(() => {
    const merged: string[] = [...GYM_CATEGORIES];
    for (const item of uniqueGymCategories(videos)) {
      if (!merged.includes(item)) merged.push(item);
    }
    return merged;
  }, [videos]);

  const visible = useMemo(
    () => filterGymVideos(videos, category, query),
    [videos, category, query]
  );

  const pickVideo = async () => {
    const { status } = await ImagePicker.requestMediaLibraryPermissionsAsync();
    if (status !== 'granted') {
      setError('Allow photo access to pick a workout video.');
      return;
    }
    const result = await ImagePicker.launchImageLibraryAsync({
      mediaTypes: ['videos'],
      allowsEditing: false,
      quality: 1,
    });
    if (result.canceled || !result.assets[0]) return;
    const asset = result.assets[0];
    const durationMs = asset.duration ?? 0;
    const next: PickedVideo = {
      uri: asset.uri,
      fileName: asset.fileName || 'workout.mp4',
      mimeType: asset.mimeType || 'video/mp4',
      durationSec: durationMs > 0 ? Math.round(durationMs / 1000) : 0,
      fileSizeBytes: asset.fileSize ?? 0,
    };
    setPicked(next);
    if (!title.trim()) {
      setTitle(next.fileName.replace(/\.mp4$/i, '').replace(/[_-]+/g, ' '));
    }
    setShowUpload(true);
  };

  const onUpload = async () => {
    if (!picked) {
      setError('Pick an MP4 first.');
      return;
    }
    if (picked.fileSizeBytes > 400_000_000) {
      setError('That video is larger than 400 MB.');
      return;
    }
    setUploading(true);
    setProgress(0);
    setError(null);
    try {
      await uploadGymVideo(
        {
          uri: picked.uri,
          fileName: picked.fileName.endsWith('.mp4') ? picked.fileName : `${picked.fileName}.mp4`,
          mimeType: picked.mimeType,
          title,
          category: uploadCategory,
          tags,
          difficulty,
          durationSec: picked.durationSec,
          description,
        },
        setProgress
      );
      setPicked(null);
      setTitle('');
      setTags('');
      setDescription('');
      setShowUpload(false);
      await load();
    } catch (err) {
      setError(gymUploadErrorMessage(err));
    } finally {
      setUploading(false);
    }
  };

  const startEdit = (video: GymVideo) => {
    setEditingId(video.id);
    setEditTitle(video.title);
    setEditCategory(video.category);
    setEditDifficulty(video.difficulty);
    setEditDescription(video.description);
  };

  const saveEdit = async (id: string) => {
    try {
      await patchGymVideo(id, {
        title: editTitle.trim(),
        category: editCategory.trim(),
        difficulty: editDifficulty.trim(),
        description: editDescription.trim(),
      });
      setEditingId(null);
      await load();
    } catch {
      setError('Could not update video.');
    }
  };

  const onDelete = (video: GymVideo) => {
    Alert.alert('Delete workout?', video.title, [
      { text: 'Cancel', style: 'cancel' },
      {
        text: 'Delete',
        style: 'destructive',
        onPress: () => {
          void deleteGymVideo(video.id)
            .then(() => load())
            .catch(() => setError('Delete failed.'));
        },
      },
    ]);
  };

  if (loading) {
    return (
      <LinearGradient
        colors={gradients.background.colors}
        start={gradients.background.start}
        end={gradients.background.end}
        style={styles.container}
      >
        <SafeAreaView style={styles.container}>
          <ActivityIndicator color={colors.primary} style={{ marginTop: spacing.xl }} />
        </SafeAreaView>
      </LinearGradient>
    );
  }

  return (
    <LinearGradient
      colors={gradients.background.colors}
      start={gradients.background.start}
      end={gradients.background.end}
      style={styles.container}
    >
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <FlatList
          data={visible}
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
              <Text style={styles.lede}>
                Workout videos live here. Morning motivation clips stay in Motivation.
              </Text>
              <TextInput
                style={styles.input}
                value={query}
                onChangeText={setQuery}
                placeholder="Search title, category, tags"
                placeholderTextColor={colors.textMuted}
              />
              <View style={styles.chips}>
                <Pressable
                  style={[styles.chip, category == null && styles.chipOn]}
                  onPress={() => setCategory(null)}
                >
                  <Text style={[styles.chipText, category == null && styles.chipTextOn]}>All</Text>
                </Pressable>
                {categories.map((item) => (
                  <Pressable
                    key={item}
                    style={[styles.chip, category === item && styles.chipOn]}
                    onPress={() => setCategory(item)}
                  >
                    <Text style={[styles.chipText, category === item && styles.chipTextOn]}>{item}</Text>
                  </Pressable>
                ))}
              </View>

              <Pressable
                style={styles.primaryBtn}
                onPress={() => {
                  setShowUpload((v) => !v);
                  if (!picked) void pickVideo();
                }}
                accessibilityLabel="Upload workout video"
              >
                <Text style={styles.primaryText}>{showUpload ? 'Hide upload' : 'Upload workout'}</Text>
              </Pressable>

              {showUpload ? (
                <View style={styles.uploadCard}>
                  <Pressable style={styles.ghostBtn} onPress={() => void pickVideo()} disabled={uploading}>
                    <Text style={styles.ghostText}>
                      {picked ? picked.fileName : 'Choose MP4 from phone'}
                    </Text>
                  </Pressable>
                  {picked ? (
                    <Text style={styles.meta}>
                      {formatGymDuration(picked.durationSec)}
                      {picked.fileSizeBytes > 0
                        ? ` · ${Math.round(picked.fileSizeBytes / (1024 * 1024))} MB`
                        : ''}
                    </Text>
                  ) : null}
                  <TextInput
                    style={styles.input}
                    value={title}
                    onChangeText={setTitle}
                    placeholder="Title"
                    placeholderTextColor={colors.textMuted}
                    editable={!uploading}
                  />
                  <Text style={styles.label}>Category</Text>
                  <View style={styles.chips}>
                    {GYM_CATEGORIES.map((item) => (
                      <Pressable
                        key={item}
                        style={[styles.chip, uploadCategory === item && styles.chipOn]}
                        onPress={() => setUploadCategory(item)}
                      >
                        <Text style={[styles.chipText, uploadCategory === item && styles.chipTextOn]}>
                          {item}
                        </Text>
                      </Pressable>
                    ))}
                  </View>
                  <TextInput
                    style={styles.input}
                    value={uploadCategory}
                    onChangeText={setUploadCategory}
                    placeholder="Category"
                    placeholderTextColor={colors.textMuted}
                    autoCapitalize="none"
                    editable={!uploading}
                  />
                  <TextInput
                    style={styles.input}
                    value={tags}
                    onChangeText={setTags}
                    placeholder="Tags, comma separated"
                    placeholderTextColor={colors.textMuted}
                    autoCapitalize="none"
                    editable={!uploading}
                  />
                  <Text style={styles.label}>Difficulty</Text>
                  <View style={styles.chips}>
                    {GYM_DIFFICULTIES.map((item) => (
                      <Pressable
                        key={item}
                        style={[styles.chip, difficulty === item && styles.chipOn]}
                        onPress={() => setDifficulty(item)}
                      >
                        <Text style={[styles.chipText, difficulty === item && styles.chipTextOn]}>
                          {item}
                        </Text>
                      </Pressable>
                    ))}
                  </View>
                  <TextInput
                    style={[styles.input, styles.multiline]}
                    value={description}
                    onChangeText={setDescription}
                    placeholder="Description"
                    placeholderTextColor={colors.textMuted}
                    multiline
                    editable={!uploading}
                  />
                  <Pressable
                    style={[styles.primaryBtn, uploading && styles.disabled]}
                    onPress={() => void onUpload()}
                    disabled={uploading}
                  >
                    {uploading ? (
                      <Text style={styles.primaryText}>Uploading {Math.round(progress * 100)}%</Text>
                    ) : (
                      <Text style={styles.primaryText}>Save to Gym</Text>
                    )}
                  </Pressable>
                </View>
              ) : null}

              {error ? <Text style={styles.error}>{error}</Text> : null}
              <Text style={styles.sectionTitle}>Library</Text>
            </View>
          }
          ListEmptyComponent={
            <Text style={styles.empty}>No workouts yet. Upload an MP4 to start the library.</Text>
          }
          renderItem={({ item }) => (
            <View style={styles.card}>
              {editingId === item.id ? (
                <View style={styles.editBlock}>
                  <TextInput style={styles.input} value={editTitle} onChangeText={setEditTitle} />
                  <TextInput
                    style={styles.input}
                    value={editCategory}
                    onChangeText={setEditCategory}
                    autoCapitalize="none"
                    placeholder="Category"
                    placeholderTextColor={colors.textMuted}
                  />
                  <TextInput
                    style={styles.input}
                    value={editDifficulty}
                    onChangeText={setEditDifficulty}
                    autoCapitalize="none"
                    placeholder="Difficulty"
                    placeholderTextColor={colors.textMuted}
                  />
                  <TextInput
                    style={[styles.input, styles.multiline]}
                    value={editDescription}
                    onChangeText={setEditDescription}
                    multiline
                    placeholder="Description"
                    placeholderTextColor={colors.textMuted}
                  />
                  <View style={styles.row}>
                    <Pressable onPress={() => void saveEdit(item.id)}>
                      <Text style={styles.link}>Save</Text>
                    </Pressable>
                    <Pressable onPress={() => setEditingId(null)}>
                      <Text style={styles.ghostText}>Cancel</Text>
                    </Pressable>
                  </View>
                </View>
              ) : (
                <>
                  <Pressable
                    onPress={() => router.push(`/gym/${item.id}` as never)}
                    accessibilityRole="button"
                    accessibilityLabel={`Play ${item.title}`}
                  >
                    <Text style={styles.clipTitle}>{item.title}</Text>
                    <Text style={styles.meta}>
                      {formatGymMeta([
                        formatGymDuration(item.durationSec),
                        item.category,
                        item.difficulty,
                      ])}
                    </Text>
                    {item.description ? (
                      <Text style={styles.desc} numberOfLines={2}>
                        {item.description}
                      </Text>
                    ) : null}
                  </Pressable>
                  <View style={styles.row}>
                    <Pressable onPress={() => router.push(`/gym/${item.id}` as never)} hitSlop={8}>
                      <Text style={styles.link}>Play</Text>
                    </Pressable>
                    <Pressable onPress={() => startEdit(item)} hitSlop={8}>
                      <Text style={styles.ghostText}>Edit</Text>
                    </Pressable>
                    <Pressable onPress={() => onDelete(item)} hitSlop={8}>
                      <Text style={styles.danger}>Delete</Text>
                    </Pressable>
                  </View>
                </>
              )}
            </View>
          )}
        />
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  list: { padding: spacing.m, paddingBottom: spacing.xl },
  header: { marginBottom: spacing.m, gap: spacing.s },
  lede: {
    fontSize: typography.fontSize.caption,
    color: colors.textSecondary,
    lineHeight: 18,
  },
  sectionTitle: {
    fontSize: typography.fontSize.title,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
    marginTop: spacing.s,
  },
  input: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    color: colors.textPrimary,
    borderWidth: 1,
    borderColor: colors.border,
  },
  multiline: { minHeight: 72, textAlignVertical: 'top' },
  chips: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.s },
  chip: {
    borderRadius: borderRadius.medium,
    borderWidth: 1,
    borderColor: colors.border,
    paddingHorizontal: spacing.s,
    paddingVertical: 6,
    backgroundColor: colors.surface,
  },
  chipOn: { backgroundColor: colors.primaryContainer, borderColor: colors.primary },
  chipText: { color: colors.textSecondary, fontSize: typography.fontSize.caption },
  chipTextOn: { color: colors.primary, fontWeight: typography.fontWeight.semibold },
  primaryBtn: {
    backgroundColor: colors.primary,
    borderRadius: borderRadius.medium,
    paddingVertical: spacing.m,
    alignItems: 'center',
  },
  disabled: { opacity: 0.6 },
  primaryText: {
    fontSize: typography.fontSize.body,
    color: colors.onPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  uploadCard: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    gap: spacing.s,
    borderWidth: 1,
    borderColor: colors.border,
  },
  ghostBtn: { paddingVertical: spacing.s },
  label: {
    fontSize: typography.fontSize.caption,
    color: colors.textMuted,
    textTransform: 'uppercase',
    letterSpacing: 0.4,
  },
  error: { fontSize: typography.fontSize.caption, color: colors.error },
  empty: {
    fontSize: typography.fontSize.body,
    color: colors.textSecondary,
    textAlign: 'center',
    marginTop: spacing.l,
  },
  card: {
    backgroundColor: colors.surface,
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    marginBottom: spacing.s,
    gap: spacing.xs,
  },
  clipTitle: {
    fontSize: typography.fontSize.body,
    color: colors.textPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
  meta: { fontSize: typography.fontSize.caption, color: colors.textSecondary },
  desc: { fontSize: typography.fontSize.caption, color: colors.textMuted },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.m, marginTop: spacing.s },
  link: { fontSize: typography.fontSize.caption, color: colors.primary, fontWeight: typography.fontWeight.semibold },
  ghostText: { fontSize: typography.fontSize.caption, color: colors.textPrimary },
  danger: { fontSize: typography.fontSize.caption, color: colors.error },
  editBlock: { gap: spacing.s },
});
