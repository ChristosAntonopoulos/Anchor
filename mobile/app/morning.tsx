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
import {
  COPY,
  STEP_SECONDS,
  currentCommand,
  currentStepTitle,
  currentSubtext,
  formatClock,
  formatMorningTriggerLabel,
  primaryLabel,
  progressMeta,
  stepProgressRatio,
  stepRemainingSeconds,
} from '../utils/morningMode';
import {
  enterMorningImmersive,
  exitMorningImmersive,
  setMorningPinEnabled,
  speakMorning,
  startMorningPin,
  stopMorningSpeech,
} from '../services/morningModeNative';
import { getRuntimeStepClipCount, getRuntimeStepSeconds } from '../utils/routineRuntime';
import {
  hydrateMorningTtsPreference,
  isMorningTtsEnabled,
  setMorningTtsEnabled,
} from '../utils/morningTtsPreference';

export default function MorningScreen() {
  const router = useRouter();
  const params = useLocalSearchParams<{ testRun?: string }>();
  const isTestRun = params.testRun === '1' || params.testRun === 'true';
  const session = useMorningModeStore((s) => s.session);
  const dispatch = useMorningModeStore((s) => s.dispatch);
  const hydrate = useMorningModeStore((s) => s.hydrate);
  const startTestRun = useMorningModeStore((s) => s.startTestRun);
  const prepareFirstTask = useMorningModeStore((s) => s.prepareFirstTask);
  const askHelp = useMorningModeStore((s) => s.askHelp);
  const fetchTasks = useTaskStore((s) => s.fetchTasks);
  const prepared = useRef(false);
  const testStarted = useRef(false);
  const [ttsEnabled, setTtsEnabled] = useState(false);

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
      dispatch({ type: 'endEarly' });
      return true;
    });
    return () => {
      back.remove();
      stopMorningSpeech();
      void exitMorningImmersive();
    };
  }, [dispatch, fetchTasks, hydrate, isTestRun, router, startTestRun]);

  useEffect(() => {
    if (session.status !== 'ACTIVE') return;
    const id = setInterval(() => {
      dispatch({ type: 'tick' });
    }, 1000);
    return () => clearInterval(id);
  }, [dispatch, session.status]);

  useEffect(() => {
    if ((session.status === 'COMPLETED' || session.status === 'ENDED_EARLY') && session.localDate) {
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
  const settle = session.currentStep === 'settle' && session.helpText !== COPY.settleStopped;
  const primary = primaryLabel(session);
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

  const onPrimary = () => {
    if (session.status === 'PAUSED' && session.currentStep !== 'settle') {
      dispatch({ type: 'resume' });
      return;
    }
    if (settle && !session.chimePlayed) {
      dispatch({ type: 'pause' });
      return;
    }
    if (session.status === 'PAUSED' && settle) {
      dispatch({ type: 'resume' });
      return;
    }
    dispatch({ type: 'ready' });
  };

  const toggleVoice = () => {
    const next = !ttsEnabled;
    setTtsEnabled(next);
    void setMorningTtsEnabled(next);
    if (!next) stopMorningSpeech();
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
          <View style={styles.top}>
            <Text style={styles.kicker}>{COPY.title}</Text>
          </View>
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
        <View style={styles.top}>
          <MorningStepDots index={progress.index} total={progress.total} label={progress.label} />
          <Pressable onPress={toggleVoice} hitSlop={12}>
            <Text style={styles.voiceToggle}>{ttsEnabled ? COPY.voiceOn : COPY.voiceOff}</Text>
          </Pressable>
        </View>

        {settle ? (
          <View style={styles.center}>
            <Text style={styles.medTitle}>{stepTitle}</Text>
            <MorningProgressRing progress={ringProgress} label={formatClock(remaining)} />
            <Text style={styles.command}>{command}</Text>
            <MorningBreath enabled={session.breathingEnabled} />
            <Pressable onPress={() => dispatch({ type: 'pause' })} hitSlop={16}>
              <Text style={styles.ghost}>{session.status === 'PAUSED' ? COPY.resume : COPY.pause}</Text>
            </Pressable>
          </View>
        ) : (
          <View style={styles.center}>
            <MorningProgressRing progress={ringProgress} label={formatClock(remaining)} />
            <Text style={styles.stepTitle}>{stepTitle}</Text>
            <Text style={styles.command}>{command}</Text>
            {sub ? <Text style={styles.sub}>{sub}</Text> : null}
            {session.currentStep === 'settle' && session.helpText === COPY.settleStopped ? (
              <Pressable onPress={() => dispatch({ type: 'quietAlternative' })} style={styles.secondaryBtn}>
                <Text style={styles.secondaryText}>{COPY.sitQuietly}</Text>
              </Pressable>
            ) : null}
          </View>
        )}

        <View style={styles.actions}>
          {!settle || session.chimePlayed || session.helpText === COPY.settleStopped ? (
            <Pressable style={styles.primary} onPress={onPrimary}>
              <Text style={styles.primaryText}>
                {session.status === 'PAUSED' && !settle ? COPY.resume : primary}
              </Text>
            </Pressable>
          ) : null}
          <View style={styles.row}>
            <Pressable onPress={() => dispatch({ type: session.status === 'PAUSED' ? 'resume' : 'pause' })}>
              <Text style={styles.ghost}>{session.status === 'PAUSED' ? COPY.resume : COPY.pause}</Text>
            </Pressable>
            <Pressable onPress={() => dispatch({ type: 'skip' })}>
              <Text style={styles.ghost}>{COPY.skip}</Text>
            </Pressable>
            <Pressable onPress={() => void askHelp()}>
              <Text style={styles.ghost}>{COPY.help}</Text>
            </Pressable>
            {session.currentStep === 'task' || session.currentStep === 'move' || session.currentStep === 'brush' ? (
              <Pressable onPress={() => dispatch({ type: session.currentStep === 'task' ? 'otherTask' : 'easier' })}>
                <Text style={styles.ghost}>{session.currentStep === 'task' ? COPY.other : COPY.easier}</Text>
              </Pressable>
            ) : null}
            {remaining <= 0 && session.currentStep !== 'water' ? (
              <Pressable onPress={() => dispatch({ type: 'extend' })}>
                <Text style={styles.ghost}>{COPY.extend}</Text>
              </Pressable>
            ) : null}
            {settle ? (
              <Pressable onPress={() => dispatch({ type: 'toggleBreathing' })}>
                <Text style={styles.ghost}>{session.breathingEnabled ? COPY.hideBreath : COPY.showBreath}</Text>
              </Pressable>
            ) : null}
          </View>
        </View>

        {session.confirmEnd ? (
          <View style={styles.confirm}>
            <Text style={styles.sub}>{COPY.endConfirm}</Text>
            <Pressable onPress={() => dispatch({ type: 'confirmEnd' })}>
              <Text style={styles.danger}>{COPY.endYes}</Text>
            </Pressable>
            <Pressable onPress={() => dispatch({ type: 'cancelEnd' })}>
              <Text style={styles.ghost}>{COPY.endNo}</Text>
            </Pressable>
          </View>
        ) : (
          <Pressable
            onLongPress={() => dispatch({ type: 'endEarly' })}
            onPress={() => dispatch({ type: 'endEarly' })}
            hitSlop={12}
            style={styles.endWrap}
          >
            <Text style={styles.end}>{COPY.end}</Text>
          </Pressable>
        )}
        <Pressable
          onLongPress={async () => {
            const next = !session.pinEnabled;
            dispatch({ type: 'setPin', enabled: next });
            await setMorningPinEnabled(next);
            if (next) await startMorningPin();
          }}
        >
          <Text style={styles.pinHint}>
            {session.currentStep === 'task'
              ? `${formatClock(getRuntimeStepSeconds('morning').task ?? STEP_SECONDS.task)}`
              : ' '}
          </Text>
        </Pressable>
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
  primaryText: {
    color: colors.onPrimary,
    fontSize: 20,
    fontWeight: typography.fontWeight.semibold,
  },
  row: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: spacing.m,
    justifyContent: 'center',
  },
  ghost: {
    color: colors.textMuted,
    fontSize: 16,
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
  confirm: {
    gap: spacing.s,
    paddingBottom: spacing.s,
    alignItems: 'center',
  },
  danger: {
    color: colors.danger,
    fontSize: 16,
  },
  endWrap: {
    alignSelf: 'center',
    paddingVertical: spacing.s,
  },
  end: {
    color: colors.textMuted,
    fontSize: 12,
    opacity: 0.55,
  },
  pinHint: {
    color: 'transparent',
    height: 8,
  },
});
