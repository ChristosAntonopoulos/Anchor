import { useLocalSearchParams, useRouter } from 'expo-router';
import { BackHandler, StyleSheet, View } from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { MotivationPlaylistPlayer } from '../components/motivation/MotivationPlaylistPlayer';

/**
 * Fullscreen motivation playlist. Reachable via pos://os/motivation
 * (including while phone-lock / show-when-locked).
 * No TTS.
 */
export default function MotivationScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ count?: string; shuffle?: string }>();
  const count = params.count ? Number(params.count) : undefined;
  const shuffle = params.shuffle === '1' || params.shuffle === 'true';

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
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#000' },
});
