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
import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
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
  height: number;
  width: number;
  userMuted: boolean;
  onEnded: () => void;
};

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

/**
 * Active-cell player. Mounted only while this clip is the visible FlatList page
 * so inactive cells never create a player, play, or steal audio focus.
 */
function ActiveMotivationClip(props: Omit<CellProps, 'active'>) {
  const [retryKey, setRetryKey] = useState(0);
  return (
    <ActiveMotivationClipPlayer
      key={`${props.clip.id}-${retryKey}`}
      {...props}
      onRetry={() => setRetryKey((k) => k + 1)}
    />
  );
}

function ActiveMotivationClipPlayer({
  clip,
  height,
  width,
  userMuted,
  onEnded,
  onRetry,
}: Omit<CellProps, 'active'> & { onRetry: () => void }) {
  const [paused, setPaused] = useState(false);
  const [progress, setProgress] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const endedRef = useRef(false);
  const uri = motivationStreamUrl(clip.id);

  const player = useVideoPlayer(uri, (instance) => {
    instance.loop = false;
    instance.muted = userMuted;
    instance.volume = 1.0;
    instance.audioMixingMode = 'doNotMix';
    instance.timeUpdateEventInterval = 0.2;
    instance.play();
  });

  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const { isPlaying } = useEvent(player, 'playingChange', { isPlaying: player.playing });

  useEffect(() => {
    player.loop = false;
    player.muted = userMuted;
    player.volume = 1.0;
    player.audioMixingMode = 'doNotMix';
  }, [player, userMuted]);

  useEffect(() => {
    if (paused) {
      player.pause();
      return;
    }
    if (!error) {
      player.play();
    }
  }, [paused, error, player]);

  useEventListener(player, 'statusChange', ({ status: next, error: nextError }) => {
    if (next === 'error') {
      setError(playbackErrorMessage(nextError ?? player.status));
      return;
    }
    if (next === 'readyToPlay' || player.playing) {
      setError(null);
    }
  });

  useEventListener(player, 'playingChange', ({ isPlaying: playing }) => {
    if (playing) setError(null);
  });

  useEventListener(player, 'timeUpdate', ({ currentTime }) => {
    const duration = player.duration;
    if (duration > 0) {
      setProgress(Math.min(1, currentTime / duration));
    }
  });

  useEventListener(player, 'playToEnd', () => {
    if (endedRef.current) return;
    endedRef.current = true;
    setProgress(1);
    onEnded();
  });

  const onTap = () => {
    if (error) {
      onRetry();
      return;
    }
    setPaused((p) => !p);
  };

  const buffering =
    !error && !paused && (status === 'loading' || status === 'idle' || (!isPlaying && progress < 0.02));

  return (
    <View style={{ width, height, backgroundColor: '#000' }}>
      <View style={StyleSheet.absoluteFillObject} pointerEvents="none">
        <VideoView
          player={player}
          style={StyleSheet.absoluteFillObject}
          nativeControls={false}
          contentFit="cover"
          allowsFullscreen={false}
          allowsPictureInPicture={false}
        />
      </View>

      <Pressable style={StyleSheet.absoluteFillObject} onPress={onTap} accessibilityLabel="Pause or resume">
        <View />
      </Pressable>

      {buffering ? (
        <View style={styles.spinnerWrap} pointerEvents="none">
          <ActivityIndicator color="#fff" size="large" />
        </View>
      ) : null}

      {paused && !error ? (
        <View style={styles.pauseMark} pointerEvents="none">
          <Text style={styles.pauseGlyph}>❚❚</Text>
        </View>
      ) : null}

      {error ? (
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

function MotivationClipCell({ clip, active, height, width, userMuted, onEnded }: CellProps) {
  if (!active) {
    return (
      <View style={{ width, height, backgroundColor: '#000' }}>
        <View style={styles.titleWrap} pointerEvents="none">
          <Text style={styles.title} numberOfLines={2}>
            {clip.title}
          </Text>
        </View>
      </View>
    );
  }

  return (
    <ActiveMotivationClip
      clip={clip}
      height={height}
      width={width}
      userMuted={userMuted}
      onEnded={onEnded}
    />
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
        extraData={`${index}-${userMuted}`}
        renderItem={({ item, index: i }) => (
          <MotivationClipCell
            clip={item}
            active={i === index}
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
