import { useLocalSearchParams, useRouter } from 'expo-router';
import { BackHandler, Pressable, StyleSheet, Text, View } from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';
import { MotivationPlaylistPlayer } from '../components/motivation/MotivationPlaylistPlayer';

/**
 * Fullscreen motivation playlist. Reachable via pos://os/motivation
 * (including while phone-lock / show-when-locked).
 * shuffle defaults to true when the param is omitted.
 * No TTS.
 */
export default function MotivationScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ count?: string; shuffle?: string }>();
  const count = params.count ? Number(params.count) : undefined;
  const shuffleParam = Array.isArray(params.shuffle) ? params.shuffle[0] : params.shuffle;
  // Default ON when omitted; only false/0 disables.
  const shuffleDefault =
    shuffleParam == null || shuffleParam === ''
      ? true
      : !(shuffleParam === '0' || shuffleParam === 'false');
  const [shuffleNonce, setShuffleNonce] = useState(0);
  const [shuffle, setShuffle] = useState(shuffleDefault);

  useEffect(() => {
    setShuffle(shuffleDefault);
  }, [shuffleDefault]);

  useEffect(() => {
    const back = BackHandler.addEventListener('hardwareBackPress', () => {
      router.back();
      return true;
    });
    return () => back.remove();
  }, [router]);

  const close = () => {
    if (router.canGoBack()) router.back();
    else router.replace('/(tabs)');
  };

  return (
    <View style={styles.root}>
      <StatusBar hidden />
      <MotivationPlaylistPlayer
        key={`pl-${shuffleNonce}-${shuffle ? 1 : 0}`}
        count={Number.isFinite(count) && (count as number) > 0 ? (count as number) : undefined}
        shuffle={shuffle}
        onComplete={close}
        onClose={close}
        showClose
      />
      <View style={styles.topBar} pointerEvents="box-none">
        <Pressable
          onPress={() => {
            setShuffle(true);
            setShuffleNonce((n) => n + 1);
          }}
          style={styles.randomBtn}
          accessibilityLabel="Play random order"
        >
          <Text style={styles.randomText}>Random</Text>
        </Pressable>
        <Pressable
          onPress={() => router.push('/more/motivation' as any)}
          style={styles.manageBtn}
          accessibilityLabel="Manage clips"
        >
          <Text style={styles.manageText}>Manage</Text>
        </Pressable>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#000' },
  topBar: {
    position: 'absolute',
    top: 48,
    right: 16,
    left: 16,
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: 12,
  },
  randomBtn: {
    paddingHorizontal: 14,
    paddingVertical: 8,
    backgroundColor: 'rgba(255,255,255,0.15)',
    borderRadius: 8,
  },
  randomText: { color: '#fff', fontWeight: '600' },
  manageBtn: {
    paddingHorizontal: 14,
    paddingVertical: 8,
  },
  manageText: { color: 'rgba(255,255,255,0.8)' },
});
