import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Pressable,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { colors, spacing, typography } from '../../constants/designTokens';
import { getGymVideo, gymStreamHeaders, gymStreamUrl } from '../../services/gymApi';
import type { GymVideo } from '../../types/gym';
import { formatGymDuration, formatGymMeta } from '../../utils/gymFormat';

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

export default function GymPlayerScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ id?: string }>();
  const id = Array.isArray(params.id) ? params.id[0] : params.id;
  const [video, setVideo] = useState<GymVideo | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  useEffect(() => {
    if (!id) {
      setLoadError('Missing video.');
      return;
    }
    void getGymVideo(id)
      .then(setVideo)
      .catch(() => setLoadError('Could not load this workout.'));
  }, [id]);

  const close = () => {
    if (router.canGoBack()) router.back();
    else router.replace('/more/gym' as never);
  };

  if (loadError) {
    return (
      <View style={styles.root}>
        <SafeAreaView style={styles.root}>
          <Pressable onPress={close} style={styles.back}>
            <Text style={styles.backText}>Back</Text>
          </Pressable>
          <Text style={styles.error}>{loadError}</Text>
        </SafeAreaView>
      </View>
    );
  }

  if (!video) {
    return (
      <View style={styles.root}>
        <ActivityIndicator color={colors.primary} style={{ marginTop: spacing.xl }} />
      </View>
    );
  }

  return <GymPlayerBody video={video} onClose={close} />;
}

function GymPlayerBody({ video, onClose }: { video: GymVideo; onClose: () => void }) {
  const viewRef = useRef<VideoView>(null);
  const [paused, setPaused] = useState(false);
  const [progress, setProgress] = useState(0);
  const [currentSec, setCurrentSec] = useState(0);
  const [durationSec, setDurationSec] = useState(video.durationSec);
  const [error, setError] = useState<string | null>(null);
  const uri = gymStreamUrl(video.id);

  const player = useVideoPlayer(
    { uri, headers: gymStreamHeaders() },
    (instance) => {
      instance.loop = false;
      instance.muted = false;
      instance.volume = 1.0;
      instance.audioMixingMode = 'doNotMix';
      instance.timeUpdateEventInterval = 0.25;
      instance.play();
    }
  );

  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const { isPlaying } = useEvent(player, 'playingChange', { isPlaying: player.playing });

  useEventListener(player, 'statusChange', ({ status: next, error: nextError }) => {
    if (next === 'error') {
      setError(playbackErrorMessage(nextError ?? player.status));
      return;
    }
    if (next === 'readyToPlay' || player.playing) setError(null);
  });

  useEventListener(player, 'timeUpdate', ({ currentTime }) => {
    const duration = player.duration;
    setCurrentSec(currentTime);
    if (duration > 0) {
      setDurationSec(Math.round(duration));
      setProgress(Math.min(1, currentTime / duration));
    }
  });

  const togglePause = useCallback(() => {
    if (error) return;
    setPaused((value) => {
      const next = !value;
      if (next) player.pause();
      else player.play();
      return next;
    });
  }, [error, player]);

  const seekToRatio = (ratio: number) => {
    const duration = player.duration || durationSec;
    if (duration <= 0) return;
    const next = Math.max(0, Math.min(duration, ratio * duration));
    player.currentTime = next;
    setCurrentSec(next);
    setProgress(next / duration);
  };

  const enterFullscreen = () => {
    void viewRef.current?.enterFullscreen();
  };

  const buffering =
    !error && !paused && (status === 'loading' || status === 'idle' || (!isPlaying && progress < 0.01));

  return (
    <View style={styles.root}>
      <StatusBar hidden />
      <SafeAreaView style={styles.root} edges={['top', 'bottom']}>
        <View style={styles.topBar}>
          <Pressable onPress={onClose} accessibilityLabel="Back to Gym">
            <Text style={styles.backText}>Back</Text>
          </Pressable>
          <Text style={styles.title} numberOfLines={1}>
            {video.title}
          </Text>
          <Pressable onPress={enterFullscreen} accessibilityLabel="Fullscreen">
            <Text style={styles.backText}>Full</Text>
          </Pressable>
        </View>

        <View style={styles.stage}>
          <VideoView
            ref={viewRef}
            player={player}
            style={StyleSheet.absoluteFillObject}
            nativeControls
            contentFit="contain"
            allowsFullscreen
            fullscreenOptions={{ enable: true }}
            allowsPictureInPicture={false}
          />
          {buffering ? (
            <View style={styles.spinnerWrap} pointerEvents="none">
              <ActivityIndicator color="#fff" size="large" />
            </View>
          ) : null}
          {error ? (
            <View style={styles.errorWrap} pointerEvents="none">
              <Text style={styles.error}>{error}</Text>
            </View>
          ) : null}
        </View>

        <View style={styles.controls}>
          <Pressable onPress={togglePause} accessibilityLabel={paused ? 'Play' : 'Pause'}>
            <Text style={styles.controlText}>{paused || !isPlaying ? 'Play' : 'Pause'}</Text>
          </Pressable>
          <Text style={styles.time}>
            {formatGymDuration(Math.round(currentSec))} / {formatGymDuration(durationSec)}
          </Text>
          <Pressable onPress={enterFullscreen} accessibilityLabel="Enter fullscreen">
            <Text style={styles.controlText}>Fullscreen</Text>
          </Pressable>
        </View>

        <Pressable
          style={styles.seekTrack}
          onPress={(event) => {
            const width = event.nativeEvent.locationX;
            // Width is resolved from layout via onLayout below if needed; fall back to progress tap using location.
            const trackWidth = seekWidth.current || 1;
            seekToRatio(Math.max(0, Math.min(1, width / trackWidth)));
          }}
          onLayout={(event) => {
            seekWidth.current = event.nativeEvent.layout.width;
          }}
          accessibilityLabel="Seek"
        >
          <View style={[styles.seekFill, { width: `${Math.round(progress * 100)}%` }]} />
        </Pressable>

        <Text style={styles.meta}>
          {formatGymMeta([video.category, video.difficulty, ...(video.tags ?? [])])}
        </Text>
        {video.description ? <Text style={styles.desc}>{video.description}</Text> : null}
      </SafeAreaView>
    </View>
  );
}

const seekWidth = { current: 1 };

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#000' },
  topBar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    gap: spacing.s,
    backgroundColor: '#000',
  },
  back: { padding: spacing.m },
  backText: { color: colors.primary, fontSize: typography.fontSize.body, fontWeight: typography.fontWeight.semibold },
  title: { flex: 1, color: '#fff', textAlign: 'center', fontSize: typography.fontSize.body },
  stage: { flex: 1, backgroundColor: '#000' },
  spinnerWrap: { ...StyleSheet.absoluteFillObject, alignItems: 'center', justifyContent: 'center' },
  pauseMark: { ...StyleSheet.absoluteFillObject, alignItems: 'center', justifyContent: 'center' },
  pauseGlyph: { color: '#fff', fontSize: 28 },
  errorWrap: { ...StyleSheet.absoluteFillObject, alignItems: 'center', justifyContent: 'center', padding: spacing.l },
  error: { color: colors.error, textAlign: 'center', padding: spacing.m },
  controls: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    paddingHorizontal: spacing.m,
    paddingTop: spacing.s,
    backgroundColor: '#000',
  },
  controlText: { color: colors.primary, fontSize: typography.fontSize.body, fontWeight: typography.fontWeight.semibold },
  time: { color: colors.textSecondary, fontSize: typography.fontSize.caption },
  seekTrack: {
    height: 18,
    marginHorizontal: spacing.m,
    marginTop: spacing.s,
    borderRadius: 9,
    backgroundColor: '#24302b',
    overflow: 'hidden',
    justifyContent: 'center',
  },
  seekFill: { height: 18, backgroundColor: colors.primary },
  meta: {
    color: colors.textSecondary,
    fontSize: typography.fontSize.caption,
    paddingHorizontal: spacing.m,
    paddingTop: spacing.s,
  },
  desc: {
    color: colors.textMuted,
    fontSize: typography.fontSize.caption,
    paddingHorizontal: spacing.m,
    paddingBottom: spacing.m,
    paddingTop: 4,
  },
});
