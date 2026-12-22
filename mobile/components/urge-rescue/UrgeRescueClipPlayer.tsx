import { useCallback, useEffect, useRef, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, View } from 'react-native';
import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { colors, spacing } from '../../constants/designTokens';
import { listMotivationClips, motivationStreamUrl } from '../../services/motivationApi';
import type { MotivationClip } from '../../types/motivation';
import { pickPlaylist } from '../../utils/motivationPlaylist';

function playbackErrorMessage(error: unknown): string {
  if (!error) return 'Playback failed.';
  if (typeof error === 'string' && error.trim()) return error;
  if (typeof error === 'object' && error !== null && 'message' in error) {
    const message = (error as { message?: unknown }).message;
    if (typeof message === 'string' && message.trim()) return message;
  }
  const text = String(error);
  return text && text !== '[object Object]' ? text : 'Playback failed.';
}

function ActiveClip({
  clip,
  onEnded,
  onRetry,
}: {
  clip: MotivationClip;
  onEnded: () => void;
  onRetry: () => void;
}) {
  const [paused, setPaused] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const endedRef = useRef(false);
  const uri = motivationStreamUrl(clip.id);

  const player = useVideoPlayer(uri, (instance) => {
    instance.loop = false;
    instance.muted = false;
    instance.volume = 1.0;
    instance.audioMixingMode = 'doNotMix';
    instance.play();
  });

  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const { isPlaying } = useEvent(player, 'playingChange', { isPlaying: player.playing });

  useEffect(() => {
    endedRef.current = false;
    setPaused(false);
    setError(null);
  }, [clip.id]);

  useEffect(() => {
    if (paused) {
      player.pause();
      return;
    }
    if (!error) player.play();
  }, [paused, error, player]);

  useEventListener(player, 'statusChange', ({ status: next, error: nextError }) => {
    if (next === 'error') {
      setError(playbackErrorMessage(nextError ?? player.status));
      return;
    }
    if (next === 'readyToPlay' || player.playing) setError(null);
  });

  useEventListener(player, 'playToEnd', () => {
    if (endedRef.current) return;
    endedRef.current = true;
    onEnded();
  });

  const buffering =
    !error && !paused && (status === 'loading' || status === 'idle' || (!isPlaying && status !== 'readyToPlay'));

  return (
    <View style={styles.stage}>
      <VideoView
        player={player}
        style={StyleSheet.absoluteFillObject}
        nativeControls={false}
        contentFit="cover"
        allowsFullscreen={false}
        allowsPictureInPicture={false}
      />
      <Pressable
        style={StyleSheet.absoluteFillObject}
        onPress={() => {
          if (error) {
            onRetry();
            return;
          }
          setPaused((p) => !p);
        }}
        accessibilityLabel="Pause or resume motivation clip"
      />
      {buffering ? (
        <View style={styles.center} pointerEvents="none">
          <ActivityIndicator color="#fff" />
        </View>
      ) : null}
      {paused && !error ? (
        <View style={styles.center} pointerEvents="none">
          <Text style={styles.pause}>❚❚</Text>
        </View>
      ) : null}
      {error ? (
        <View style={styles.center} pointerEvents="none">
          <Text style={styles.error}>{error}</Text>
        </View>
      ) : null}
      <Text style={styles.title} numberOfLines={2}>
        {clip.title}
      </Text>
    </View>
  );
}

export function UrgeRescueClipPlayer() {
  const [clips, setClips] = useState<MotivationClip[]>([]);
  const [index, setIndex] = useState(0);
  const [retry, setRetry] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const all = await listMotivationClips();
        if (cancelled) return;
        const list = pickPlaylist(all, { shuffle: true });
        setClips(list);
        setIndex(0);
        setError(list.length === 0 ? 'No motivation clips yet. Add some in Settings → Motivation.' : null);
      } catch (e) {
        console.warn('[urge-rescue] clip list failed', e);
        if (!cancelled) setError('Could not load motivation clips.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  const nextClip = useCallback(() => {
    setIndex((current) => {
      if (clips.length === 0) return 0;
      return (current + 1) % clips.length;
    });
  }, [clips.length]);

  const clip = clips[index];

  return (
    <View style={styles.wrap}>
      <View style={styles.header}>
        <Text style={styles.heading}>Motivation</Text>
        <Pressable
          onPress={nextClip}
          disabled={clips.length < 2}
          style={[styles.nextBtn, clips.length < 2 ? styles.nextDisabled : null]}
          accessibilityRole="button"
          accessibilityLabel="Next clip"
        >
          <Text style={styles.nextText}>Next clip</Text>
        </Pressable>
      </View>
      {loading ? (
        <View style={styles.stage}>
          <ActivityIndicator color="#fff" />
        </View>
      ) : error || !clip ? (
        <View style={styles.stage}>
          <Text style={styles.error}>{error ?? 'Nothing to play.'}</Text>
        </View>
      ) : (
        <ActiveClip
          key={`${clip.id}-${retry}`}
          clip={clip}
          onEnded={nextClip}
          onRetry={() => setRetry((n) => n + 1)}
        />
      )}
      {clips.length > 0 ? (
        <Text style={styles.counter}>
          {index + 1} / {clips.length}
        </Text>
      ) : null}
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: { marginTop: spacing.m },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    marginBottom: spacing.s,
  },
  heading: { color: colors.textPrimary, fontSize: 16, fontWeight: '600' },
  nextBtn: {
    paddingHorizontal: 12,
    paddingVertical: 8,
    borderRadius: 10,
    backgroundColor: colors.primaryContainer,
  },
  nextDisabled: { opacity: 0.45 },
  nextText: { color: colors.primary, fontSize: 14, fontWeight: '600' },
  stage: {
    height: 280,
    borderRadius: 16,
    overflow: 'hidden',
    backgroundColor: '#000',
    alignItems: 'center',
    justifyContent: 'center',
  },
  center: {
    ...StyleSheet.absoluteFillObject,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: spacing.m,
  },
  pause: { color: 'rgba(255,255,255,0.9)', fontSize: 36, fontWeight: '600' },
  error: { color: '#fff', textAlign: 'center', paddingHorizontal: spacing.m },
  title: {
    position: 'absolute',
    left: spacing.m,
    right: spacing.m,
    bottom: spacing.m,
    color: '#fff',
    fontSize: 14,
    fontWeight: '600',
  },
  counter: {
    marginTop: 6,
    color: colors.textMuted,
    fontSize: 12,
    textAlign: 'right',
  },
});
