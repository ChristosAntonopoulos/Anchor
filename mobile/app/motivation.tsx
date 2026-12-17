import { useLocalSearchParams, useRouter } from 'expo-router';
import { BackHandler, Pressable, StyleSheet, Text, View } from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { MotivationPlaylistPlayer } from '../components/motivation/MotivationPlaylistPlayer';

/**
 * Fullscreen Reels-style motivation feed. Reachable via pos://os/motivation
 * (including while phone-lock / show-when-locked).
 * shuffle defaults to true when the param is omitted (lock Motivation = random order).
 * No TTS.
 */
export default function MotivationScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ count?: string; shuffle?: string }>();
  const countRaw = Array.isArray(params.count) ? params.count[0] : params.count;
  const count = countRaw ? Number(countRaw) : undefined;
  const shuffleParam = Array.isArray(params.shuffle) ? params.shuffle[0] : params.shuffle;
  // Default ON when omitted; only false/0 disables.
  const shuffle =
    shuffleParam == null || shuffleParam === ''
      ? true
      : !(shuffleParam === '0' || shuffleParam === 'false');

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
        count={Number.isFinite(count) && (count as number) > 0 ? (count as number) : undefined}
        shuffle={shuffle}
        onComplete={close}
        onClose={close}
        showClose
      />
      <Pressable
        onPress={() => router.push('/more/motivation' as any)}
        style={styles.manage}
        accessibilityLabel="Manage clips"
        hitSlop={10}
      >
        <Text style={styles.manageText}>Manage</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#000' },
  manage: {
    position: 'absolute',
    top: 52,
    left: 72,
    paddingHorizontal: 8,
    paddingVertical: 6,
  },
  manageText: { color: 'rgba(255,255,255,0.55)', fontSize: 13 },
});
