import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ActivityIndicator,
  FlatList,
  Pressable,
  StyleSheet,
  Text,
  useWindowDimensions,
  View,
  ViewToken,
  type NativeScrollEvent,
  type NativeSyntheticEvent,
} from 'react-native';
import { Audio, AVPlaybackStatus, ResizeMode, Video } from 'expo-av';
import { Ionicons } from '@expo/vector-icons';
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

type CellProps = {
  clip: MotivationClip;
  active: boolean;
  preload: boolean;
  height: number;
  width: number;
  userMuted: boolean;
  onEnded: () => void;
};

/**
 * Single full-screen clip cell. Guarantees autoplay on Android (incl. lock):
 * audio mode → apply user mute preference → play; retry on stall/error.
 * Never mutes unless the user explicitly muted (`userMuted`).
 */
function MotivationClipCell({
  clip,
  active,
  preload,
  height,
  width,
  userMuted,
  onEnded,
}: CellProps) {
  const videoRef = useRef<Video>(null);
  const [paused, setPaused] = useState(false);
  const [buffering, setBuffering] = useState(true);
  const [progress, setProgress] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [retryKey, setRetryKey] = useState(0);
  const retryCount = useRef(0);
  const playAttempt = useRef(0);
  const userMutedRef = useRef(userMuted);
  const playTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const uri = motivationStreamUrl(clip.id);

  useEffect(() => {
    userMutedRef.current = userMuted;
  }, [userMuted]);

  useEffect(() => {
    retryCount.current = 0;
    playAttempt.current = 0;
    setPaused(false);
    setBuffering(true);
    setProgress(0);
    setError(null);
  }, [clip.id, retryKey]);

  useEffect(() => {
    return () => {
      if (playTimerRef.current) {
        clearTimeout(playTimerRef.current);
        playTimerRef.current = null;
      }
    };
  }, [clip.id, retryKey]);

  const ensureAudioMode = useCallback(async () => {
    try {
      await Audio.setAudioModeAsync({
        playsInSilentModeIOS: true,
        staysActiveInBackground: false,
        shouldDuckAndroid: true,
        playThroughEarpieceAndroid: false,
      });
    } catch (e) {
      console.warn('[motivation] Audio.setAudioModeAsync failed', e);
    }
  }, []);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      await ensureAudioMode();
      if (cancelled) return;
    })();
    return () => {
      cancelled = true;
    };
  }, [ensureAudioMode]);

  const applyMuteState = useCallback(async (v: Video, muted: boolean) => {
    try {
      await v.setIsMutedAsync(muted);
      await v.setVolumeAsync(1);
    } catch {
      // ignore — status self-heal will retry
    }
  }, []);

  const forcePlay = useCallback(async () => {
    const v = videoRef.current;
    if (!v) return;
    playAttempt.current += 1;
    try {
      await ensureAudioMode();
      // Only mute when the user explicitly muted; never force-mute for autoplay.
      await applyMuteState(v, userMutedRef.current);
      await v.playAsync();
      await applyMuteState(v, userMutedRef.current);
    } catch (e) {
      console.warn('[motivation] playAsync failed', clip.id, e);
      setError('Could not start playback.');
    }
  }, [applyMuteState, clip.id, ensureAudioMode]);

  // Keep native mute in sync when the session toggle changes.
  useEffect(() => {
    const v = videoRef.current;
    if (!v || !active) return;
    void applyMuteState(v, userMuted);
  }, [active, applyMuteState, userMuted]);

  useEffect(() => {
    if (playTimerRef.current) {
      clearTimeout(playTimerRef.current);
      playTimerRef.current = null;
    }
    if (!active) {
      void videoRef.current?.pauseAsync().catch(() => undefined);
      return;
    }
    if (paused) {
      void videoRef.current?.pauseAsync().catch(() => undefined);
      return;
    }
    playTimerRef.current = setTimeout(() => {
      playTimerRef.current = null;
      void forcePlay();
    }, 50);
    return () => {
      if (playTimerRef.current) {
        clearTimeout(playTimerRef.current);
        playTimerRef.current = null;
      }
    };
  }, [active, paused, forcePlay, retryKey]);

  const scheduleRetry = useCallback(
    (reason: string) => {
      if (retryCount.current >= 3) {
        console.warn('[motivation] giving up retries', clip.id, reason);
        setError('Playback failed. Tap to retry.');
        setBuffering(false);
        return;
      }
      retryCount.current += 1;
      console.warn('[motivation] retry', retryCount.current, reason, clip.id);
      setError(null);
      setBuffering(true);
      setRetryKey((k) => k + 1);
    },
    [clip.id]
  );

  const onStatus = (status: AVPlaybackStatus) => {
    if (!status.isLoaded) {
      if (status.error) {
        console.warn('[motivation] load error', clip.id, status.error);
        scheduleRetry(String(status.error));
      }
      return;
    }

    const duration = status.durationMillis ?? 0;
    if (duration > 0) {
      setProgress(Math.min(1, (status.positionMillis ?? 0) / duration));
    }

    const isBuffering = status.isBuffering === true;
    const isPlaying = status.isPlaying === true;
    if (active && !paused) {
      setBuffering(isBuffering || (!isPlaying && (status.positionMillis ?? 0) < 200));
    } else {
      setBuffering(false);
    }

    // Self-heal: if playing but mute drift vs user preference, re-apply.
    if (
      active &&
      !paused &&
      status.isLoaded &&
      isPlaying &&
      status.isMuted !== userMutedRef.current
    ) {
      const v = videoRef.current;
      if (v) {
        void applyMuteState(v, userMutedRef.current);
      }
    }

    // Stall recovery: loaded, should be playing, but not.
    if (
      active &&
      !paused &&
      status.isLoaded &&
      !isPlaying &&
      !isBuffering &&
      (status.positionMillis ?? 0) === 0 &&
      playAttempt.current > 0 &&
      playAttempt.current < 4
    ) {
      void forcePlay();
    }

    if (status.didJustFinish) {
      setProgress(1);
      onEnded();
    }
  };

  const onTap = () => {
    if (error) {
      retryCount.current = 0;
      setRetryKey((k) => k + 1);
      setPaused(false);
      return;
    }
    setPaused((p) => !p);
  };

  // Mount video when active or adjacent (preload).
  const mount = active || preload;

  return (
    <View style={{ width, height, backgroundColor: '#000' }}>
      {mount ? (
        <Video
          key={`${clip.id}-${retryKey}`}
          ref={videoRef}
          style={StyleSheet.absoluteFillObject}
          source={{ uri }}
          resizeMode={ResizeMode.COVER}
          shouldPlay={active && !paused}
          isLooping={false}
          isMuted={userMuted}
          volume={1}
          progressUpdateIntervalMillis={200}
          useNativeControls={false}
          onPlaybackStatusUpdate={onStatus}
        />
      ) : null}

      <Pressable style={StyleSheet.absoluteFillObject} onPress={onTap} accessibilityLabel="Pause or resume">
        <View />
      </Pressable>

      {(buffering && active && !error) || (active && !mount) ? (
        <View style={styles.spinnerWrap} pointerEvents="none">
          <ActivityIndicator color="#fff" size="large" />
        </View>
      ) : null}

      {paused && active && !error ? (
        <View style={styles.pauseMark} pointerEvents="none">
          <Text style={styles.pauseGlyph}>❚❚</Text>
        </View>
      ) : null}

      {error && active ? (
        <View style={styles.errorWrap} pointerEvents="none">
          <Text style={styles.errorText}>{error}</Text>
        </View>
      ) : null}

      <View style={styles.progressTrack} pointerEvents="none">
        <View style={[styles.progressFill, { width: `${Math.round(progress * 100)}%` }]} />
      </View>

      <View style={styles.titleWrap} pointerEvents="none">
        <Text style={styles.title} numberOfLines={2}>
          {clip.title}
        </Text>
      </View>
    </View>
  );
}

export function MotivationPlaylistPlayer({
  count,
  shuffle = false,
  onComplete,
  onClose,
  showClose = true,
}: Props) {
  const { height, width } = useWindowDimensions();
  const listRef = useRef<FlatList<MotivationClip>>(null);
  const [clips, setClips] = useState<MotivationClip[]>([]);
  const [index, setIndex] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  /** Session-level mute; default unmuted; survives swipe between clips. */
  const [userMuted, setUserMuted] = useState(false);
  const indexRef = useRef(0);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const all = await listMotivationClips();
        if (cancelled) return;
        const list = pickPlaylist(all, { shuffle, count });
        setClips(list);
        setIndex(0);
        indexRef.current = 0;
        setError(list.length === 0 ? 'No motivation clips yet.' : null);
      } catch (e) {
        console.warn('[motivation] list failed', e);
        if (!cancelled) setError('Could not load clips.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [count, shuffle]);

  const goTo = useCallback(
    (next: number, animated = true) => {
      if (next < 0) return;
      if (next >= clips.length) {
        onComplete?.();
        return;
      }
      indexRef.current = next;
      setIndex(next);
      listRef.current?.scrollToIndex({ index: next, animated });
    },
    [clips.length, onComplete]
  );

  const onEnded = useCallback(() => {
    goTo(indexRef.current + 1);
  }, [goTo]);

  const onViewableItemsChanged = useRef(({ viewableItems }: { viewableItems: ViewToken[] }) => {
    const first = viewableItems.find((v) => v.isViewable && typeof v.index === 'number');
    if (first && typeof first.index === 'number' && first.index !== indexRef.current) {
      indexRef.current = first.index;
      setIndex(first.index);
    }
  }).current;

  const viewabilityConfig = useRef({ itemVisiblePercentThreshold: 80 }).current;

  // Also accept horizontal fling via nested horizontal swipe on the same list (vertical primary).
  const lastOffset = useRef(0);
  const onScrollEnd = (e: NativeSyntheticEvent<NativeScrollEvent>) => {
    const y = e.nativeEvent.contentOffset.y;
    const next = Math.round(y / Math.max(height, 1));
    lastOffset.current = y;
    if (next !== indexRef.current && next >= 0 && next < clips.length) {
      indexRef.current = next;
      setIndex(next);
    }
  };

  // Left/right swipe: wrap with a horizontal gesture via Pressable? Use a thin Pan overlay.
  // Simpler: also support horizontal FlatList paging by detecting dx — use onMoveShouldSetResponder.
  const touchStart = useRef<{ x: number; y: number } | null>(null);

  if (loading) {
    return (
      <View style={styles.root}>
        <ActivityIndicator color="#fff" size="large" />
      </View>
    );
  }

  if (error || clips.length === 0) {
    return (
      <View style={styles.root}>
        <Text style={styles.errorText}>{error ?? 'Nothing to play.'}</Text>
        {onComplete ? (
          <Pressable onPress={onComplete} style={styles.continueBtn}>
            <Text style={styles.continueText}>Continue</Text>
          </Pressable>
        ) : null}
        {showClose && onClose ? (
          <Pressable onPress={onClose} style={styles.closeBtn} accessibilityLabel="Close">
            <Text style={styles.closeGlyph}>✕</Text>
          </Pressable>
        ) : null}
      </View>
    );
  }

  return (
    <View
      style={styles.root}
      onTouchStart={(e) => {
        touchStart.current = { x: e.nativeEvent.pageX, y: e.nativeEvent.pageY };
      }}
      onTouchEnd={(e) => {
        const start = touchStart.current;
        touchStart.current = null;
        if (!start) return;
        const dx = e.nativeEvent.pageX - start.x;
        const dy = e.nativeEvent.pageY - start.y;
        if (Math.abs(dx) < 60 || Math.abs(dx) < Math.abs(dy)) return;
        if (dx < 0) goTo(indexRef.current + 1);
        else goTo(indexRef.current - 1);
      }}
    >
      <FlatList
        ref={listRef}
        data={clips}
        keyExtractor={(item) => item.id}
        pagingEnabled
        showsVerticalScrollIndicator={false}
        showsHorizontalScrollIndicator={false}
        decelerationRate="fast"
        snapToInterval={height}
        snapToAlignment="start"
        disableIntervalMomentum
        getItemLayout={(_, i) => ({ length: height, offset: height * i, index: i })}
        onMomentumScrollEnd={onScrollEnd}
        onViewableItemsChanged={onViewableItemsChanged}
        viewabilityConfig={viewabilityConfig}
        windowSize={3}
        initialNumToRender={1}
        maxToRenderPerBatch={2}
        removeClippedSubviews={false}
        renderItem={({ item, index: i }) => (
          <MotivationClipCell
            clip={item}
            active={i === index}
            preload={Math.abs(i - index) === 1}
            height={height}
            width={width}
            userMuted={userMuted}
            onEnded={onEnded}
          />
        )}
      />

      <View style={styles.metaTop} pointerEvents="box-none">
        <Text style={styles.counter}>
          {index + 1} / {clips.length}
        </Text>
        <View style={styles.metaActions} pointerEvents="box-none">
          <Pressable
            onPress={() => setUserMuted((m) => !m)}
            style={styles.muteBtn}
            accessibilityLabel={userMuted ? 'Unmute' : 'Mute'}
            accessibilityRole="button"
            hitSlop={12}
          >
            <Ionicons
              name={userMuted ? 'volume-mute' : 'volume-high'}
              size={22}
              color="#fff"
            />
            <Text style={styles.muteLabel}>{userMuted ? 'Unmute' : 'Mute'}</Text>
          </Pressable>
          {showClose && onClose ? (
            <Pressable onPress={onClose} style={styles.closeBtn} accessibilityLabel="Close" hitSlop={12}>
              <Text style={styles.closeGlyph}>✕</Text>
            </Pressable>
          ) : (
            <View style={{ width: 40 }} />
          )}
        </View>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
    backgroundColor: '#000',
    justifyContent: 'center',
  },
  spinnerWrap: {
    ...StyleSheet.absoluteFillObject,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: 'rgba(0,0,0,0.25)',
  },
  pauseMark: {
    ...StyleSheet.absoluteFillObject,
    alignItems: 'center',
    justifyContent: 'center',
  },
  pauseGlyph: {
    color: 'rgba(255,255,255,0.85)',
    fontSize: 42,
    fontWeight: '600',
  },
  errorWrap: {
    ...StyleSheet.absoluteFillObject,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: spacing.l,
  },
  errorText: {
    color: '#fff',
    fontSize: typography.fontSize.body,
    textAlign: 'center',
  },
  progressTrack: {
    position: 'absolute',
    left: 0,
    right: 0,
    bottom: 0,
    height: 2,
    backgroundColor: 'rgba(255,255,255,0.2)',
  },
  progressFill: {
    height: 2,
    backgroundColor: colors.primary,
  },
  titleWrap: {
    position: 'absolute',
    left: spacing.m,
    right: spacing.m,
    bottom: spacing.l,
  },
  title: {
    color: '#fff',
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
    textShadowColor: 'rgba(0,0,0,0.6)',
    textShadowOffset: { width: 0, height: 1 },
    textShadowRadius: 4,
  },
  metaTop: {
    position: 'absolute',
    top: 48,
    left: spacing.m,
    right: spacing.m,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  metaActions: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.s,
  },
  counter: {
    color: 'rgba(255,255,255,0.7)',
    fontSize: typography.fontSize.caption,
  },
  muteBtn: {
    minHeight: 40,
    paddingHorizontal: 12,
    borderRadius: 20,
    alignItems: 'center',
    justifyContent: 'center',
    flexDirection: 'row',
    gap: 6,
    backgroundColor: 'rgba(0,0,0,0.35)',
  },
  muteLabel: {
    color: '#fff',
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.semibold,
  },
  closeBtn: {
    width: 40,
    height: 40,
    borderRadius: 20,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: 'rgba(0,0,0,0.35)',
  },
  closeGlyph: {
    color: '#fff',
    fontSize: 18,
    fontWeight: '600',
  },
  continueBtn: {
    marginTop: spacing.m,
    alignSelf: 'center',
    backgroundColor: colors.primary,
    paddingHorizontal: spacing.l,
    paddingVertical: spacing.m,
    borderRadius: 8,
  },
  continueText: {
    color: colors.onPrimary,
    fontWeight: typography.fontWeight.semibold,
  },
});
