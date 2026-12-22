import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Animated,
  BackHandler,
  KeyboardAvoidingView,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { SafeAreaView } from 'react-native-safe-area-context';
import { UrgeRescueClipPlayer } from '../components/urge-rescue/UrgeRescueClipPlayer';
import { colors, spacing } from '../constants/designTokens';
import { getUrgeRescueSummary, postUrgeRescueWin, updateUrgeRescueWhy } from '../services/urgeRescueApi';
import {
  DEFAULT_URGE_WHY,
  URGE_RESCUE_SECONDS,
  breathingPrompt,
  coldWaterPrompt,
  formatCountdown,
  normalizeUrgeSource,
} from '../utils/urgeRescue';

/**
 * One-tap Urge Rescue. No TTS. Motivation clips come from /api/motivation/clips.
 */
export default function UrgeRescueScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ source?: string }>();
  const source = normalizeUrgeSource(params.source);
  const startedAt = useRef(Date.now());
  const breathScale = useRef(new Animated.Value(1)).current;
  const [remaining, setRemaining] = useState(URGE_RESCUE_SECONDS);
  const [why, setWhy] = useState(DEFAULT_URGE_WHY);
  const [draftWhy, setDraftWhy] = useState(DEFAULT_URGE_WHY);
  const [editingWhy, setEditingWhy] = useState(false);
  const [streak, setStreak] = useState(0);
  const [savingWhy, setSavingWhy] = useState(false);
  const [logging, setLogging] = useState(false);
  const [won, setWon] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const elapsed = URGE_RESCUE_SECONDS - remaining;
  const breath = useMemo(() => breathingPrompt(elapsed), [elapsed]);

  const close = useCallback(() => {
    if (router.canGoBack()) router.back();
    else router.replace('/(tabs)');
  }, [router]);

  useEffect(() => {
    const back = BackHandler.addEventListener('hardwareBackPress', () => {
      close();
      return true;
    });
    return () => back.remove();
  }, [close]);

  useEffect(() => {
    const tick = setInterval(() => {
      const gone = Math.floor((Date.now() - startedAt.current) / 1000);
      setRemaining(Math.max(0, URGE_RESCUE_SECONDS - gone));
    }, 250);
    return () => clearInterval(tick);
  }, []);

  useEffect(() => {
    const loop = Animated.loop(
      Animated.sequence([
        Animated.timing(breathScale, { toValue: 1.18, duration: 4000, useNativeDriver: true }),
        Animated.timing(breathScale, { toValue: 1, duration: 4000, useNativeDriver: true }),
      ])
    );
    loop.start();
    return () => loop.stop();
  }, [breathScale]);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const summary = await getUrgeRescueSummary();
        if (cancelled) return;
        setWhy(summary.whyText || DEFAULT_URGE_WHY);
        setDraftWhy(summary.whyText || DEFAULT_URGE_WHY);
        setStreak(summary.streak || 0);
      } catch (e) {
        console.warn('[urge-rescue] summary failed', e);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  const saveWhy = async () => {
    const next = draftWhy.trim();
    if (!next) {
      setError('Write why you are doing this.');
      return;
    }
    setSavingWhy(true);
    setError(null);
    try {
      const saved = await updateUrgeRescueWhy(next);
      setWhy(saved.whyText);
      setDraftWhy(saved.whyText);
      setEditingWhy(false);
    } catch (e) {
      console.warn('[urge-rescue] save why failed', e);
      setError('Could not save why. Try again.');
    } finally {
      setSavingWhy(false);
    }
  };

  const markPassed = async () => {
    if (logging || won) return;
    setLogging(true);
    setError(null);
    try {
      const win = await postUrgeRescueWin({
        source,
        durationSeconds: Math.floor((Date.now() - startedAt.current) / 1000),
        completedCountdown: remaining <= 0,
      });
      setStreak(win.streak);
      setWon(true);
    } catch (e) {
      console.warn('[urge-rescue] win failed', e);
      setError('Could not log the win. Try again.');
    } finally {
      setLogging(false);
    }
  };

  return (
    <SafeAreaView style={styles.root} edges={['top', 'bottom']}>
      <StatusBar style="light" />
      <KeyboardAvoidingView style={styles.root} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
          <View style={styles.topRow}>
            <Pressable onPress={close} accessibilityRole="button" accessibilityLabel="Close Urge Rescue">
              <Text style={styles.close}>Close</Text>
            </Pressable>
            <Text style={styles.streak}>Streak {streak}</Text>
          </View>

          <Text style={styles.kicker}>Urge Rescue</Text>
          <Text style={styles.timer}>{formatCountdown(remaining)}</Text>
          <Text style={styles.timerHint}>
            {remaining > 0 ? 'Stay with the reset. The urge peaks and falls.' : 'Reset window complete.'}
          </Text>

          <View style={styles.promptCard}>
            <Animated.View style={[styles.breathDot, { transform: [{ scale: breathScale }] }]} />
            <Text style={styles.breath}>{breath}</Text>
            <Text style={styles.cold}>{coldWaterPrompt()}</Text>
          </View>

          <UrgeRescueClipPlayer />

          <View style={styles.whyCard}>
            <View style={styles.whyHeader}>
              <Text style={styles.whyLabel}>Why I’m doing this</Text>
              <Pressable
                onPress={() => {
                  setDraftWhy(why);
                  setEditingWhy((v) => !v);
                }}
                accessibilityRole="button"
                accessibilityLabel="Edit why"
              >
                <Text style={styles.edit}>{editingWhy ? 'Cancel' : 'Edit'}</Text>
              </Pressable>
            </View>
            {editingWhy ? (
              <>
                <TextInput
                  value={draftWhy}
                  onChangeText={setDraftWhy}
                  multiline
                  maxLength={400}
                  style={styles.whyInput}
                  placeholder="Why you are doing this"
                  placeholderTextColor={colors.textMuted}
                />
                <Pressable
                  onPress={() => void saveWhy()}
                  disabled={savingWhy}
                  style={styles.saveBtn}
                  accessibilityRole="button"
                  accessibilityLabel="Save why"
                >
                  {savingWhy ? <ActivityIndicator color={colors.onPrimary} /> : <Text style={styles.saveText}>Save</Text>}
                </Pressable>
              </>
            ) : (
              <Text style={styles.whyText}>{why}</Text>
            )}
          </View>

          {error ? <Text style={styles.error}>{error}</Text> : null}

          {won ? (
            <View style={styles.wonCard}>
              <Text style={styles.wonTitle}>Urge passed</Text>
              <Text style={styles.wonBody}>Logged for tonight’s streak. Current streak: {streak}.</Text>
              <Pressable onPress={close} style={styles.passBtn} accessibilityRole="button" accessibilityLabel="Done">
                <Text style={styles.passText}>Done</Text>
              </Pressable>
            </View>
          ) : (
            <Pressable
              onPress={() => void markPassed()}
              disabled={logging}
              style={styles.passBtn}
              accessibilityRole="button"
              accessibilityLabel="Urge passed"
            >
              {logging ? <ActivityIndicator color={colors.onPrimary} /> : <Text style={styles.passText}>Urge passed</Text>}
            </Pressable>
          )}
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.m, paddingBottom: spacing.xl },
  topRow: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  close: { color: colors.textSecondary, fontSize: 16 },
  streak: { color: colors.primary, fontSize: 14, fontWeight: '600' },
  kicker: {
    marginTop: spacing.m,
    color: colors.danger,
    fontSize: 13,
    fontWeight: '700',
    letterSpacing: 0.8,
    textTransform: 'uppercase',
  },
  timer: {
    marginTop: 4,
    color: colors.textPrimary,
    fontSize: 64,
    fontWeight: '700',
    letterSpacing: 1,
  },
  timerHint: { color: colors.textSecondary, fontSize: 15, marginTop: 4 },
  promptCard: {
    marginTop: spacing.m,
    padding: spacing.m,
    borderRadius: 16,
    backgroundColor: colors.surface,
    alignItems: 'center',
  },
  breathDot: {
    width: 56,
    height: 56,
    borderRadius: 28,
    backgroundColor: colors.primaryContainer,
    borderWidth: 1,
    borderColor: colors.primary,
    marginBottom: spacing.s,
  },
  breath: { color: colors.textPrimary, fontSize: 18, fontWeight: '600' },
  cold: { color: colors.textSecondary, fontSize: 14, marginTop: 6, textAlign: 'center' },
  whyCard: {
    marginTop: spacing.m,
    padding: spacing.m,
    borderRadius: 16,
    backgroundColor: colors.surface,
  },
  whyHeader: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  whyLabel: { color: colors.textPrimary, fontSize: 16, fontWeight: '600' },
  edit: { color: colors.primary, fontSize: 14, fontWeight: '600' },
  whyText: { color: colors.textSecondary, fontSize: 16, marginTop: spacing.s, lineHeight: 22 },
  whyInput: {
    marginTop: spacing.s,
    minHeight: 88,
    color: colors.textPrimary,
    borderWidth: 1,
    borderColor: colors.borderSubtle,
    borderRadius: 12,
    padding: spacing.s,
    textAlignVertical: 'top',
  },
  saveBtn: {
    marginTop: spacing.s,
    alignSelf: 'flex-start',
    backgroundColor: colors.primary,
    paddingHorizontal: 16,
    paddingVertical: 10,
    borderRadius: 10,
  },
  saveText: { color: colors.onPrimary, fontWeight: '700' },
  error: { color: colors.danger, marginTop: spacing.s },
  passBtn: {
    marginTop: spacing.l,
    backgroundColor: colors.primary,
    borderRadius: 14,
    paddingVertical: 16,
    alignItems: 'center',
  },
  passText: { color: colors.onPrimary, fontSize: 18, fontWeight: '700' },
  wonCard: {
    marginTop: spacing.l,
    padding: spacing.m,
    borderRadius: 16,
    backgroundColor: colors.successContainer,
  },
  wonTitle: { color: colors.success, fontSize: 20, fontWeight: '700' },
  wonBody: { color: colors.textSecondary, marginTop: 6, marginBottom: spacing.s },
});
