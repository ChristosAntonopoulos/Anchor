import { useCallback, useEffect, useRef, useState } from 'react';
import { BackHandler, Pressable, StyleSheet, Text, View } from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { colors, spacing, typography } from '../constants/designTokens';
import { NightBreath } from '../components/night/NightBreath';
import { MorningProgressRing } from '../components/morning/MorningProgressRing';
import { MorningStepDots } from '../components/morning/MorningStepDots';
import { MotivationPlaylistPlayer } from '../components/motivation/MotivationPlaylistPlayer';
import { PrepChecklist } from '../components/prep/PrepChecklist';
import { useNightModeStore } from '../store/useNightModeStore';
import { useTaskStore } from '../store/useTaskStore';
import { useReadyCooldown } from '../hooks/useReadyCooldown';
import {
  COPY,
  currentCommand,
  currentStepTitle,
  currentSubtext,
  formatClock,
  formatNightTriggerLabel,
  progressMeta,
  stepProgressRatio,
  stepRemainingSeconds,
} from '../utils/nightMode';
import {
  enterNightImmersive,
  exitNightImmersive,
  speakNight,
  stopNightSpeech,
} from '../services/nightModeNative';
import { getRuntimeStepClipCount, isPrepChecklistStep } from '../utils/routineRuntime';
import { listPrepItems, patchPrepItem, type PrepItem } from '../services/prepItemsApi';
import {
  armMandatoryRoutineLock,
  clearMandatoryRoutineLock,
  tryRoutineEmergencyPass,
} from '../utils/routineLock';

export default function NightScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ testRun?: string }>();
  const isTestRun = params.testRun === '1' || params.testRun === 'true';
  const session = useNightModeStore((s) => s.session);
  const dispatch = useNightModeStore((s) => s.dispatch);
  const hydrate = useNightModeStore((s) => s.hydrate);
  const startTestRun = useNightModeStore((s) => s.startTestRun);
  const prepareTomorrowPlan = useNightModeStore((s) => s.prepareTomorrowPlan);
  const fetchTasks = useTaskStore((s) => s.fetchTasks);
  const prepared = useRef(false);
  const testStarted = useRef(false);
  const [prepItems, setPrepItems] = useState<PrepItem[]>([]);
  const [prepAllChecked, setPrepAllChecked] = useState(false);

  const mandatoryActive =
    !isTestRun && !session.testRun && (session.status === 'ACTIVE' || session.status === 'PAUSED');
  const isPrep = session.status === 'ACTIVE' && isPrepChecklistStep(session.currentStep, 'night');
  const cooldown = useReadyCooldown(
    session.status === 'ACTIVE' ? `${session.currentStep}:${session.currentSubstep}` : null,
    session.status === 'ACTIVE'
  );

  const loadPrep = useCallback(async () => {
    try {
      const list = await listPrepItems();
      setPrepItems(list.items);
      setPrepAllChecked(list.allChecked);
    } catch {
      setPrepItems([]);
      setPrepAllChecked(false);
    }
  }, []);

  useEffect(() => {
    if (isTestRun) {
      if (!testStarted.current) {
        testStarted.current = true;
        void startTestRun();
      }
    } else {
      void hydrate();
    }
    void fetchTasks();
    void enterNightImmersive();
    const back = BackHandler.addEventListener('hardwareBackPress', () => {
      const current = useNightModeStore.getState().session;
      if (current.testRun || current.status === 'NOT_DUE' || current.status === 'WAITING_FOR_FIRST_UNLOCK') {
        router.replace('/(tabs)');
        return true;
      }
      return true;
    });
    return () => {
      back.remove();
      stopNightSpeech();
      void clearMandatoryRoutineLock();
      void exitNightImmersive();
    };
  }, [dispatch, fetchTasks, hydrate, isTestRun, router, startTestRun]);

  useEffect(() => {
    if (!mandatoryActive) {
      void clearMandatoryRoutineLock();
      return;
    }
    void armMandatoryRoutineLock('night');
  }, [mandatoryActive]);

  useEffect(() => {
    if (session.status !== 'ACTIVE') return;
    const id = setInterval(() => {
      dispatch({ type: 'tick' });
    }, 1000);
    return () => clearInterval(id);
  }, [dispatch, session.status]);

  useEffect(() => {
    if ((session.status === 'COMPLETED' || session.status === 'ENDED_EARLY') && session.localDate) {
      void clearMandatoryRoutineLock();
      void exitNightImmersive();
      router.replace(isTestRun || session.testRun ? '/more/settings' : '/(tabs)');
    }
  }, [isTestRun, router, session.localDate, session.status, session.testRun]);

  useEffect(() => {
    if (session.currentStep === 'close' && !prepared.current) {
      prepared.current = true;
      void prepareTomorrowPlan();
    }
  }, [prepareTomorrowPlan, session.currentStep]);

  useEffect(() => {
    if (isPrep || session.status === 'ACTIVE') {
      void loadPrep();
    }
  }, [isPrep, loadPrep, session.status, session.currentStep]);

  const remaining = stepRemainingSeconds(session);
  const command = currentCommand(session);
  const sub = currentSubtext(session);
  const breathe = session.currentStep === 'breathe';
  const waiting = session.status === 'NOT_DUE' || session.status === 'WAITING_FOR_FIRST_UNLOCK';
  const progress = progressMeta(session);
  const ringProgress = stepProgressRatio(session);
  const stepTitle = currentStepTitle(session);
  const readyEnabled = cooldown.ready && (!isPrep || prepAllChecked);

  useEffect(() => {
    if (session.status !== 'ACTIVE') return;
    if (session.currentStep === 'motivation_video') return;
    if (isPrep) return;
    speakNight(command);
  }, [command, isPrep, session.currentStep, session.status]);

  const onReady = () => {
    if (!readyEnabled) return;
    dispatch({ type: 'ready' });
  };

  const onTogglePrep = async (item: PrepItem) => {
    try {
      await patchPrepItem(item.id, { checked: !item.checked });
      const next = await listPrepItems();
      setPrepItems(next.items);
      setPrepAllChecked(next.allChecked);
    } catch {
      // keep prior ticks
    }
  };

  const onEmergencyLongPress = async () => {
    if (isTestRun || session.testRun) {
      dispatch({ type: 'confirmEnd' });
      return;
    }
    const ok = await tryRoutineEmergencyPass();
    if (ok) dispatch({ type: 'confirmEnd' });
  };

  if (session.status === 'ACTIVE' && session.currentStep === 'motivation_video') {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <MotivationPlaylistPlayer
          count={getRuntimeStepClipCount('night', 'motivation_video')}
          onComplete={() => dispatch({ type: 'ready' })}
          showClose={false}
        />
      </View>
    );
  }

  if (waiting) {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
          <Text style={styles.kicker}>{COPY.title}</Text>
          <View style={styles.center}>
            <Text style={styles.command}>After {formatNightTriggerLabel()}, on the first unlock.</Text>
            <Text style={styles.sub}>Same evening routine as your schedule block. One unlock. Once a day.</Text>
          </View>
          <Pressable onPress={() => router.replace('/(tabs)')} style={styles.primary}>
            <Text style={styles.primaryText}>Back</Text>
          </Pressable>
        </SafeAreaView>
      </View>
    );
  }

  return (
    <View style={styles.root}>
      <StatusBar hidden />
      <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
        <Pressable onLongPress={() => void onEmergencyLongPress()} delayLongPress={5000} style={styles.top}>
          <MorningStepDots index={progress.index} total={progress.total} label={progress.label} />
        </Pressable>

        {isPrep ? (
          <View style={styles.center}>
            <Text style={styles.stepTitle}>{stepTitle}</Text>
            <Text style={styles.command}>{command}</Text>
            <PrepChecklist items={prepItems} onToggle={(item) => void onTogglePrep(item)} />
          </View>
        ) : breathe ? (
          <View style={styles.center}>
            <Text style={styles.medTitle}>{stepTitle}</Text>
            <MorningProgressRing progress={ringProgress} label={formatClock(remaining)} />
            <Text style={styles.command}>{command}</Text>
            <NightBreath enabled={session.breathingEnabled} />
          </View>
        ) : (
          <View style={styles.center}>
            <MorningProgressRing progress={ringProgress} label={formatClock(remaining)} />
            <Text style={styles.stepTitle}>{stepTitle}</Text>
            <Text style={styles.command}>{command}</Text>
            {sub ? <Text style={styles.sub}>{sub}</Text> : null}
          </View>
        )}

        <View style={styles.actions}>
          <Pressable
            style={[styles.primary, !readyEnabled ? styles.primaryDisabled : null]}
            onPress={onReady}
            disabled={!readyEnabled}
          >
            <Text style={styles.primaryText}>
              {!cooldown.ready
                ? cooldown.label
                : isPrep && !prepAllChecked
                  ? 'Tick all items'
                  : cooldown.label}
            </Text>
          </Pressable>
        </View>
      </SafeAreaView>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
    backgroundColor: '#070A09',
  },
  safe: {
    flex: 1,
    paddingHorizontal: spacing.l,
    paddingBottom: spacing.l,
  },
  top: {
    paddingTop: spacing.m,
    gap: 4,
  },
  kicker: {
    color: colors.textMuted,
    letterSpacing: 2,
    fontSize: 12,
    fontWeight: typography.fontWeight.semibold,
  },
  center: {
    flex: 1,
    justifyContent: 'center',
    gap: spacing.m,
  },
  stepTitle: {
    color: colors.textMuted,
    fontSize: 15,
    letterSpacing: 0.5,
  },
  command: {
    color: colors.textPrimary,
    fontSize: 28,
    lineHeight: 36,
    fontWeight: typography.fontWeight.semibold,
  },
  sub: {
    color: colors.textSecondary,
    fontSize: 17,
    lineHeight: 24,
  },
  medTitle: {
    color: colors.textSecondary,
    fontSize: 18,
    letterSpacing: 1,
  },
  actions: {
    gap: spacing.m,
    paddingBottom: spacing.m,
  },
  primary: {
    backgroundColor: colors.primary,
    borderRadius: 16,
    paddingVertical: 18,
    alignItems: 'center',
  },
  primaryDisabled: {
    opacity: 0.55,
  },
  primaryText: {
    color: colors.onPrimary,
    fontSize: 20,
    fontWeight: typography.fontWeight.semibold,
  },
});
