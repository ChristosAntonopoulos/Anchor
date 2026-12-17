import { useEffect, useRef, useState } from 'react';
import { BackHandler, Pressable, StyleSheet, Text, View } from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { colors, spacing, typography } from '../constants/designTokens';
import { MorningBreath } from '../components/morning/MorningBreath';
import { MorningProgressRing } from '../components/morning/MorningProgressRing';
import { MorningStepDots } from '../components/morning/MorningStepDots';
import { MotivationPlaylistPlayer } from '../components/motivation/MotivationPlaylistPlayer';
import { MorningMotivationBackground } from '../components/motivation/MorningMotivationBackground';
import { useMorningModeStore } from '../store/useMorningModeStore';
import { useTaskStore } from '../store/useTaskStore';
import { useReadyCooldown } from '../hooks/useReadyCooldown';
import {
  COPY,
  currentCommand,
  currentStepTitle,
  currentSubtext,
  formatClock,
  formatMorningTriggerLabel,
  progressMeta,
  stepProgressRatio,
  stepRemainingSeconds,
} from '../utils/morningMode';
import {
  enterMorningImmersive,
  exitMorningImmersive,
  speakMorning,
  stopMorningSpeech,
} from '../services/morningModeNative';
import { getRuntimeStepClipCount } from '../utils/routineRuntime';
import {
  hydrateMorningTtsPreference,
  isMorningTtsEnabled,
  setMorningTtsEnabled,
} from '../utils/morningTtsPreference';
import {
  armMandatoryRoutineLock,
  clearMandatoryRoutineLock,
  tryRoutineEmergencyPass,
} from '../utils/routineLock';

export default function MorningScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ testRun?: string }>();
  const isTestRun = params.testRun === '1' || params.testRun === 'true';
  const session = useMorningModeStore((s) => s.session);
  const dispatch = useMorningModeStore((s) => s.dispatch);
  const hydrate = useMorningModeStore((s) => s.hydrate);
  const startTestRun = useMorningModeStore((s) => s.startTestRun);
  const prepareFirstTask = useMorningModeStore((s) => s.prepareFirstTask);
  const fetchTasks = useTaskStore((s) => s.fetchTasks);
  const prepared = useRef(false);
  const testStarted = useRef(false);
  const [ttsEnabled, setTtsEnabled] = useState(false);

  const mandatoryActive =
    !isTestRun && !session.testRun && (session.status === 'ACTIVE' || session.status === 'PAUSED');
  const cooldown = useReadyCooldown(
    session.status === 'ACTIVE' ? `${session.currentStep}:${session.currentSubstep}` : null,
    session.status === 'ACTIVE'
  );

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
    void enterMorningImmersive();
    void hydrateMorningTtsPreference().then((on) => setTtsEnabled(on));
    const back = BackHandler.addEventListener('hardwareBackPress', () => {
      const current = useMorningModeStore.getState().session;
      if (current.testRun || current.status === 'NOT_DUE' || current.status === 'WAITING_FOR_FIRST_UNLOCK' || current.status === 'READY') {
        router.replace('/(tabs)');
        return true;
      }
      // Mandatory: no exit via back.
      return true;
    });
    return () => {
      back.remove();
      stopMorningSpeech();
      void clearMandatoryRoutineLock();
      void exitMorningImmersive();
    };
  }, [dispatch, fetchTasks, hydrate, isTestRun, router, startTestRun]);

  useEffect(() => {
    if (!mandatoryActive) {
      void clearMandatoryRoutineLock();
      return;
    }
    void armMandatoryRoutineLock('morning');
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
      void exitMorningImmersive();
      router.replace(isTestRun || session.testRun ? '/more/settings' : '/(tabs)');
    }
  }, [isTestRun, router, session.localDate, session.status, session.testRun]);

  useEffect(() => {
    if (session.currentStep === 'task' && !prepared.current) {
      prepared.current = true;
      void prepareFirstTask();
    }
  }, [prepareFirstTask, session.currentStep]);

  const remaining = stepRemainingSeconds(session);
  const command = currentCommand(session);
  const sub = currentSubtext(session);
  const settle = session.currentStep === 'settle';
  const waiting = session.status === 'NOT_DUE' || session.status === 'WAITING_FOR_FIRST_UNLOCK';
  const startGate = session.status === 'READY';
  const winOffer = session.winOffer === true;
  const progress = progressMeta(session);
  const ringProgress = stepProgressRatio(session);
  const stepTitle = currentStepTitle(session);

  useEffect(() => {
    if (session.status !== 'ACTIVE') return;
    if (session.currentStep === 'motivation_video') return;
    if (!isMorningTtsEnabled()) return;
    speakMorning(command);
  }, [command, session.currentStep, session.status, ttsEnabled]);

  const onReady = () => {
    if (!cooldown.ready) return;
    dispatch({ type: 'ready' });
  };

  const toggleVoice = () => {
    const next = !ttsEnabled;
    setTtsEnabled(next);
    void setMorningTtsEnabled(next);
    if (!next) stopMorningSpeech();
  };

  const onEmergencyLongPress = async () => {
    if (isTestRun || session.testRun) {
      dispatch({ type: 'confirmEnd' });
      return;
    }
    const ok = await tryRoutineEmergencyPass();
    if (ok) {
      dispatch({ type: 'confirmEnd' });
    }
  };

  if (waiting) {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
          <Text style={styles.kicker}>{COPY.title}</Text>
          <View style={styles.center}>
            <Text style={styles.command}>After {formatMorningTriggerLabel()}, on the first unlock.</Text>
            <Text style={styles.sub}>Same morning routine as your schedule block. One unlock. Once a day.</Text>
          </View>
          <Pressable onPress={() => router.replace('/(tabs)')} style={styles.primary}>
            <Text style={styles.primaryText}>Back</Text>
          </Pressable>
        </SafeAreaView>
      </View>
    );
  }

  if (session.status === 'ACTIVE' && session.currentStep === 'motivation_video') {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <MotivationPlaylistPlayer
          count={getRuntimeStepClipCount('morning', 'motivation_video')}
          shuffle
          onComplete={() => dispatch({ type: 'ready' })}
          showClose={false}
        />
      </View>
    );
  }

  if (startGate) {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
          <View style={styles.top}>
            <Text style={styles.kicker}>{COPY.title}</Text>
            <Pressable onPress={toggleVoice} hitSlop={12}>
              <Text style={styles.voiceToggle}>{ttsEnabled ? COPY.voiceOn : COPY.voiceOff}</Text>
            </Pressable>
          </View>
          <View style={styles.center}>
            <Text style={styles.greeting}>{COPY.startGreeting}</Text>
            <Text style={styles.promise}>{COPY.startPromise}</Text>
          </View>
          <View style={styles.actions}>
            <Pressable style={styles.primary} onPress={() => dispatch({ type: 'begin', shorter: true })}>
              <Text style={styles.primaryText}>{COPY.startPrimary}</Text>
            </Pressable>
            <Pressable style={styles.secondaryBtn} onPress={() => dispatch({ type: 'begin', shorter: false })}>
              <Text style={styles.secondaryText}>{COPY.startFull}</Text>
            </Pressable>
          </View>
        </SafeAreaView>
      </View>
    );
  }

  if (winOffer) {
    return (
      <View style={styles.root}>
        <StatusBar hidden />
        <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
          <View style={styles.center}>
            <Text style={styles.greeting}>{COPY.winTitle}</Text>
            <Text style={styles.promise}>{COPY.winPrompt}</Text>
          </View>
          <View style={styles.actions}>
            <Pressable style={styles.primary} onPress={() => dispatch({ type: 'continueAfterWin' })}>
              <Text style={styles.primaryText}>{COPY.winContinue}</Text>
            </Pressable>
            <Pressable style={styles.secondaryBtn} onPress={() => dispatch({ type: 'finishAfterWin' })}>
              <Text style={styles.secondaryText}>{COPY.winDone}</Text>
            </Pressable>
          </View>
        </SafeAreaView>
      </View>
    );
  }

  return (
    <View style={styles.root}>
      <StatusBar hidden />
      <MorningMotivationBackground active={session.status === 'ACTIVE'} />
      <SafeAreaView style={styles.safe} edges={['top', 'bottom']}>
        <Pressable onLongPress={() => void onEmergencyLongPress()} delayLongPress={5000} style={styles.top}>
          <MorningStepDots index={progress.index} total={progress.total} label={progress.label} />
        </Pressable>

        {settle ? (
          <View style={styles.center}>
            <Text style={styles.medTitle}>{stepTitle}</Text>
            <MorningProgressRing progress={ringProgress} label={formatClock(remaining)} />
            <Text style={styles.command}>{command}</Text>
            <MorningBreath enabled={session.breathingEnabled} />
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
            style={[styles.primary, !cooldown.ready ? styles.primaryDisabled : null]}
            onPress={onReady}
            disabled={!cooldown.ready}
          >
            <Text style={styles.primaryText}>{cooldown.label}</Text>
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
    gap: 8,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  kicker: {
    color: colors.textMuted,
    letterSpacing: 2,
    fontSize: 12,
    fontWeight: typography.fontWeight.semibold,
  },
  voiceToggle: {
    color: colors.textMuted,
    fontSize: 13,
  },
  center: {
    flex: 1,
    justifyContent: 'center',
    alignItems: 'center',
    gap: spacing.m,
  },
  greeting: {
    color: colors.textPrimary,
    fontSize: 40,
    lineHeight: 48,
    fontWeight: typography.fontWeight.semibold,
    textAlign: 'center',
  },
  promise: {
    color: colors.textSecondary,
    fontSize: 22,
    lineHeight: 30,
    textAlign: 'center',
  },
  stepTitle: {
    color: colors.textMuted,
    fontSize: 15,
    letterSpacing: 0.5,
    textAlign: 'center',
  },
  command: {
    color: colors.textPrimary,
    fontSize: 28,
    lineHeight: 36,
    fontWeight: typography.fontWeight.semibold,
    textAlign: 'center',
  },
  sub: {
    color: colors.textSecondary,
    fontSize: 17,
    lineHeight: 24,
    textAlign: 'center',
  },
  medTitle: {
    color: colors.textSecondary,
    fontSize: 18,
    letterSpacing: 1,
  },
  actions: {
    gap: spacing.m,
    paddingBottom: spacing.m,
    width: '100%',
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
  secondaryBtn: {
    alignSelf: 'center',
    borderWidth: 1,
    borderColor: colors.borderSubtle,
    borderRadius: 12,
    paddingHorizontal: spacing.l,
    paddingVertical: spacing.m,
    minWidth: '70%',
    alignItems: 'center',
  },
  secondaryText: {
    color: colors.textSecondary,
    fontSize: 16,
  },
});
