import { useCallback, useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native';
import { Video, ResizeMode, AVPlaybackStatus } from 'expo-av';
import { colors, spacing, typography } from '../../constants/designTokens';
import { listMotivationClips, motivationStreamUrl } from '../../services/motivationApi';
import type { MotivationClip } from '../../types/motivation';
import { pickPlaylist } from '../../utils/motivationPlaylist';

type Props = {
  /** How many clips to play (default: all enabled). */
  count?: number;
  shuffle?: boolean;
  /** Called when the required clips are finished or skipped through. */
  onComplete?: () => void;
  /** Close / back without completing the routine step. */
  onClose?: () => void;
  showClose?: boolean;
};

export function MotivationPlaylistPlayer({
  count,
  shuffle = false,
  onComplete,
  onClose,
  showClose = true,
}: Props) {
  const videoRef = useRef<Video>(null);
  const [clips, setClips] = useState<MotivationClip[]>([]);
  const [index, setIndex] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const all = await listMotivationClips();
        if (cancelled) return;
        const list = pickPlaylist(all, { shuffle, count });
        setClips(list);
        setIndex(0);
        setError(list.length === 0 ? 'No motivation clips yet.' : null);
      } catch {
        if (!cancelled) setError('Could not load clips.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [count, shuffle]);

  const advance = useCallback(() => {
    setIndex((i) => {
      const next = i + 1;
      if (next >= clips.length) {
        onComplete?.();
        return i;
      }
      return next;
    });
  }, [clips.length, onComplete]);

  const onStatus = (status: AVPlaybackStatus) => {
    if (!status.isLoaded) return;
    if (status.didJustFinish) advance();
  };

  const current = clips[index];
  const uri = current ? motivationStreamUrl(current.id) : null;

  return (
    <View style={styles.root}>
      {loading ? (
        <ActivityIndicator color={colors.textPrimary} />
      ) : error || !uri ? (
        <View style={styles.center}>
          <Text style={styles.error}>{error ?? 'Nothing to play.'}</Text>
          {onComplete ? (
            <Pressable onPress={onComplete} style={styles.btn}>
              <Text style={styles.btnText}>Continue</Text>
            </Pressable>
          ) : null}
        </View>
      ) : (
        <>
          <Video
            key={current.id}
            ref={videoRef}
            style={styles.video}
            source={{ uri }}
            resizeMode={ResizeMode.CONTAIN}
            shouldPlay
            useNativeControls={false}
            onPlaybackStatusUpdate={onStatus}
          />
          <View style={styles.overlay}>
            <Text style={styles.title}>{current.title}</Text>
            <Text style={styles.meta}>
              {index + 1} / {clips.length}
            </Text>
            <View style={styles.row}>
              <Pressable onPress={advance} style={styles.btn} accessibilityLabel="Next clip">
                <Text style={styles.btnText}>{index + 1 >= clips.length ? 'Done' : 'Next'}</Text>
              </Pressable>
              <Pressable onPress={advance} style={styles.ghost} accessibilityLabel="Skip clip">
                <Text style={styles.ghostText}>Skip</Text>
              </Pressable>
              {showClose && onClose ? (
                <Pressable onPress={onClose} style={styles.ghost} accessibilityLabel="Close">
                  <Text style={styles.ghostText}>Close</Text>
                </Pressable>
              ) : null}
            </View>
          </View>
        </>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
    backgroundColor: '#000',
    justifyContent: 'center',
  },
  video: {
    ...StyleSheet.absoluteFillObject,
  },
  overlay: {
    position: 'absolute',
    left: 0,
    right: 0,
    bottom: 0,
    padding: spacing.L,
    paddingBottom: spacing.XL,
    backgroundColor: 'rgba(0,0,0,0.45)',
  },
  center: {
    alignItems: 'center',
    padding: spacing.L,
    gap: spacing.M,
  },
  title: {
    ...typography.title,
    color: '#fff',
    marginBottom: spacing.XS,
  },
  meta: {
    ...typography.caption,
    color: 'rgba(255,255,255,0.7)',
    marginBottom: spacing.M,
  },
  error: {
    ...typography.body,
    color: '#fff',
    textAlign: 'center',
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.M,
  },
  btn: {
    backgroundColor: colors.primary,
    paddingHorizontal: spacing.L,
    paddingVertical: spacing.M,
    borderRadius: 8,
  },
  btnText: {
    ...typography.body,
    color: '#fff',
    fontWeight: '600',
  },
  ghost: {
    paddingHorizontal: spacing.M,
    paddingVertical: spacing.M,
  },
  ghostText: {
    ...typography.body,
    color: 'rgba(255,255,255,0.85)',
  },
});
