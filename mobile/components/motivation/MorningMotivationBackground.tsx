import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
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
 * Hidden expo-video player used as morning background audio.
 * Plays one random enabled clip when ACTIVE and the API setting is on.
 */
export function MorningMotivationBackground({ active }: Props) {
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
      return;
    }

    let cancelled = false;
    (async () => {
      try {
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

  if (!active || skipped || !uri) return null;

  return (
    <MorningMotivationPlayer
      uri={uri}
      title={title}
      muted={muted}
      onToggleMute={() => setMuted((m) => !m)}
      onSkip={() => {
        setSkipped(true);
        setUri(null);
      }}
      onEnded={() => {
        setSkipped(true);
        setUri(null);
      }}
    />
  );
}

function MorningMotivationPlayer({
  uri,
  title,
  muted,
  onToggleMute,
  onSkip,
  onEnded,
}: {
  uri: string;
  title: string | null;
  muted: boolean;
  onToggleMute: () => void;
  onSkip: () => void;
  onEnded: () => void;
}) {
  const player = useVideoPlayer(uri, (instance) => {
    instance.loop = false;
    instance.muted = muted;
    instance.volume = 1.0;
    instance.audioMixingMode = 'doNotMix';
    instance.play();
  });

  useEffect(() => {
    player.muted = muted;
    player.volume = 1.0;
    player.audioMixingMode = 'doNotMix';
  }, [muted, player]);

  useEventListener(player, 'playToEnd', onEnded);

  return (
    <View style={styles.wrap} pointerEvents="box-none">
      <VideoView
        player={player}
        style={styles.hidden}
        nativeControls={false}
        contentFit="cover"
        allowsFullscreen={false}
        allowsPictureInPicture={false}
      />
      <View style={styles.bar}>
        <Text style={styles.label} numberOfLines={1}>
          {title ?? 'Motivation'}
        </Text>
        <Pressable onPress={onToggleMute} hitSlop={10} accessibilityLabel="Mute motivation">
          <Text style={styles.action}>{muted ? 'Unmute' : 'Mute'}</Text>
        </Pressable>
        <Pressable onPress={onSkip} hitSlop={10} accessibilityLabel="Skip motivation">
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
