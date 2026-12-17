import { useEffect, useRef, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { Audio, ResizeMode, Video, AVPlaybackStatus } from 'expo-av';
import { colors, spacing, typography } from '../../constants/designTokens';
import {
  getMotivationSettings,
  listMotivationClips,
  motivationStreamUrl,
} from '../../services/motivationApi';
import { pickPlaylist } from '../../utils/motivationPlaylist';

type Props = {
  /** When false, stop and hide controls. */
  active: boolean;
};

/**
 * Hidden expo-av Video used as morning background audio.
 * Plays one random enabled clip when ACTIVE and the API setting is on.
 */
export function MorningMotivationBackground({ active }: Props) {
  const videoRef = useRef<Video>(null);
  const [uri, setUri] = useState<string | null>(null);
  const [muted, setMuted] = useState(false);
  const [skipped, setSkipped] = useState(false);
  const [title, setTitle] = useState<string | null>(null);

  useEffect(() => {
    if (!active) {
      setUri(null);
      setTitle(null);
      setSkipped(false);
      setMuted(false);
      void videoRef.current?.stopAsync().catch(() => undefined);
      return;
    }

    let cancelled = false;
    (async () => {
      try {
        await Audio.setAudioModeAsync({
          playsInSilentModeIOS: true,
          staysActiveInBackground: false,
          shouldDuckAndroid: true,
        });
        const [settings, clips] = await Promise.all([
          getMotivationSettings(),
          listMotivationClips(),
        ]);
        if (cancelled) return;
        const enabled = clips.some((c) => c.enabled !== false);
        // Default on when enabled clips exist and setting is true (API default true).
        if (!settings.morningBackgroundEnabled || !enabled) {
          setUri(null);
          return;
        }
        const list = pickPlaylist(clips, { shuffle: true, count: 1 });
        const clip = list[0];
        if (!clip) {
          setUri(null);
          return;
        }
        setTitle(clip.title);
        setUri(motivationStreamUrl(clip.id));
      } catch {
        if (!cancelled) setUri(null);
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [active]);

  useEffect(() => {
    if (!active || skipped) {
      void videoRef.current?.stopAsync().catch(() => undefined);
    }
  }, [active, skipped]);

  if (!active || skipped || !uri) return null;

  const onStatus = (status: AVPlaybackStatus) => {
    if (!status.isLoaded) return;
    if (status.didJustFinish) {
      setSkipped(true);
      setUri(null);
    }
  };

  return (
    <View style={styles.wrap} pointerEvents="box-none">
      <Video
        ref={videoRef}
        style={styles.hidden}
        source={{ uri }}
        resizeMode={ResizeMode.CONTAIN}
        shouldPlay
        isMuted={muted}
        volume={muted ? 0 : 1}
        useNativeControls={false}
        onPlaybackStatusUpdate={onStatus}
      />
      <View style={styles.bar}>
        <Text style={styles.label} numberOfLines={1}>
          {title ?? 'Motivation'}
        </Text>
        <Pressable onPress={() => setMuted((m) => !m)} hitSlop={10} accessibilityLabel="Mute motivation">
          <Text style={styles.action}>{muted ? 'Unmute' : 'Mute'}</Text>
        </Pressable>
        <Pressable
          onPress={() => {
            setSkipped(true);
            setUri(null);
            void videoRef.current?.stopAsync().catch(() => undefined);
          }}
          hitSlop={10}
          accessibilityLabel="Skip motivation"
        >
          <Text style={styles.action}>Skip</Text>
        </Pressable>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: {
    position: 'absolute',
    left: 0,
    right: 0,
    bottom: 0,
    zIndex: 20,
  },
  hidden: {
    width: 1,
    height: 1,
    opacity: 0,
    position: 'absolute',
  },
  bar: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.m,
    paddingHorizontal: spacing.m,
    paddingVertical: spacing.s,
    backgroundColor: 'rgba(0,0,0,0.55)',
  },
  label: {
    flex: 1,
    color: 'rgba(255,255,255,0.85)',
    fontSize: typography.fontSize.caption,
  },
  action: {
    color: colors.primary,
    fontSize: typography.fontSize.caption,
    fontWeight: typography.fontWeight.semibold,
  },
});
