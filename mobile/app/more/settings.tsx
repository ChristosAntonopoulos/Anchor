import { View, Text, StyleSheet, ScrollView, Switch, Pressable, TouchableOpacity } from 'react-native';
import { useEffect, useState } from 'react';
import { SafeAreaView } from 'react-native-safe-area-context';
import { LinearGradient } from 'expo-linear-gradient';
import { useRouter } from 'expo-router';
import Constants from 'expo-constants';
import { colors, spacing, typography, gradients, borderRadius, shadows } from '../../constants/designTokens';
import { CHECK_IN_COPY } from '../../constants/checkIn';
import { CrisisCard } from '../../components/checkIn/CrisisCard';
import { useCheckInStore } from '../../store/useCheckInStore';
import { useExecutionStore } from '../../store/useExecutionStore';
import { ExecutionProfileCard } from '../../components/execution/ExecutionProfileCard';
import { hasLauncherModule, openEditHome, previewHome, useAsHome } from '../../services/launcherNative';
import {
  hydrateMorningTtsPreference,
  isMorningTtsEnabled,
  setMorningTtsEnabled,
} from '../../utils/morningTtsPreference';
import {
  hydrateNightTtsPreference,
  isNightTtsEnabled,
  setNightTtsEnabled,
} from '../../utils/nightTtsPreference';
import {
  getLauncherStartPage,
  hydrateLauncherStartPage,
  setLauncherStartPage,
  type LauncherStartPage,
} from '../../utils/launcherStartPage';
import { stopMorningSpeech } from '../../services/morningModeNative';
import { stopNightSpeech } from '../../services/nightModeNative';

function installedVersionLabel(): string {
  const name =
    Constants.nativeApplicationVersion ??
    Constants.expoConfig?.version ??
    null;
  const code = Constants.nativeBuildVersion ?? null;
  if (name && code) return `${name} (${code})`;
  if (name) return name;
  if (code) return String(code);
  return '—';
}

export default function SettingsScreen() {
  const router = useRouter();
  const [notificationsEnabled, setNotificationsEnabled] = useState(true);
  const [morningVoice, setMorningVoice] = useState(false);
  const [nightVoice, setNightVoice] = useState(false);
  const [startPage, setStartPage] = useState<LauncherStartPage>('home');
  const [versionLabel] = useState(installedVersionLabel);
  const usePreviousEntries = useCheckInStore((state) => state.usePreviousEntries);
  const profile = useExecutionStore((state) => state.profile);
  const fetchProfile = useExecutionStore((state) => state.fetchProfile);
  const saveProfile = useExecutionStore((state) => state.saveProfile);
  const review = useExecutionStore((state) => state.review);
  const runReview = useExecutionStore((state) => state.runReview);

  useEffect(() => {
    void fetchProfile();
    void hydrateMorningTtsPreference().then(() => setMorningVoice(isMorningTtsEnabled()));
    void hydrateNightTtsPreference().then(() => setNightVoice(isNightTtsEnabled()));
    void hydrateLauncherStartPage().then(() => setStartPage(getLauncherStartPage()));
  }, [fetchProfile]);

  const chooseStartPage = (page: LauncherStartPage) => {
    setStartPage(page);
    void setLauncherStartPage(page);
  };

  return (
    <LinearGradient
      colors={gradients.background.colors}
      start={gradients.background.start}
      end={gradients.background.end}
      style={styles.container}
    >
      <SafeAreaView style={styles.container} edges={['top']}>
        <ScrollView style={styles.scrollView} showsVerticalScrollIndicator={false}>
          <View style={styles.content}>
            {profile ? (
              <View style={styles.section}>
                <ExecutionProfileCard
                  profile={profile}
                  onChange={(patch) => void saveProfile(patch)}
                  review={review}
                  onReview={() => void runReview()}
                />
              </View>
            ) : null}

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Home & Display</Text>
              {hasLauncherModule ? (
                <>
                  <View style={styles.settingItem}>
                    <LinearGradient
                      colors={[colors.surface, colors.surface]}
                      start={{ x: 0, y: 0 }}
                      end={{ x: 1, y: 1 }}
                      style={styles.settingCardColumn}
                    >
                      <Text style={styles.settingLabel}>Opens as home</Text>
                      <Text style={styles.settingDescription}>
                        Which launcher page opens first. Swipe left or right to move between Home and Developer.
                      </Text>
                      <View style={styles.choiceRow}>
                        <Pressable
                          onPress={() => chooseStartPage('home')}
                          style={[styles.choiceChip, startPage === 'home' && styles.choiceChipOn]}
                          accessibilityRole="button"
                          accessibilityState={{ selected: startPage === 'home' }}
                          accessibilityLabel="Open Home page first"
                        >
                          <Text style={[styles.choiceText, startPage === 'home' && styles.choiceTextOn]}>Home</Text>
                        </Pressable>
                        <Pressable
                          onPress={() => chooseStartPage('developer')}
                          style={[styles.choiceChip, startPage === 'developer' && styles.choiceChipOn]}
                          accessibilityRole="button"
                          accessibilityState={{ selected: startPage === 'developer' }}
                          accessibilityLabel="Open Developer page first"
                        >
                          <Text style={[styles.choiceText, startPage === 'developer' && styles.choiceTextOn]}>
                            Developer
                          </Text>
                        </Pressable>
                      </View>
                    </LinearGradient>
                  </View>
                  <Pressable
                    onPress={() => void previewHome()}
                    style={styles.settingItem}
                    accessibilityRole="button"
                    accessibilityLabel="Preview Home"
                  >
                    <LinearGradient
                      colors={[colors.surface, colors.surface]}
                      start={{ x: 0, y: 0 }}
                      end={{ x: 1, y: 1 }}
                      style={styles.settingCard}
                    >
                      <View style={styles.settingContent}>
                        <Text style={styles.settingLabel}>Preview Home</Text>
                        <Text style={styles.settingDescription}>
                          Open the launcher as it will look: Next, Today, favorites, and a dock for Wallet, Grok, Cursor, and Spotify.
                        </Text>
                      </View>
                    </LinearGradient>
                  </Pressable>
                  <Pressable
                    onPress={() => void openEditHome()}
                    style={styles.settingItem}
                    accessibilityRole="button"
                    accessibilityLabel="Edit Home layout"
                  >
                    <LinearGradient
                      colors={[colors.surface, colors.surface]}
                      start={{ x: 0, y: 0 }}
                      end={{ x: 1, y: 1 }}
                      style={styles.settingCard}
                    >
                      <View style={styles.settingContent}>
                        <Text style={styles.settingLabel}>Edit Home layout</Text>
                        <Text style={styles.settingDescription}>
                          Choose widgets on Home and Developer pages.
                        </Text>
                      </View>
                    </LinearGradient>
                  </Pressable>
                  <Pressable
                    onPress={() => void useAsHome()}
                    style={styles.settingItem}
                    accessibilityRole="button"
                    accessibilityLabel="Use Personal AI as Home"
                  >
                    <LinearGradient
                      colors={[colors.surface, colors.surface]}
                      start={{ x: 0, y: 0 }}
                      end={{ x: 1, y: 1 }}
                      style={styles.settingCard}
                    >
                      <View style={styles.settingContent}>
                        <Text style={styles.settingLabel}>Use Personal AI as Home</Text>
                        <Text style={styles.settingDescription}>
                          Android will ask you to set this app as the Home app. Change the default launcher later in system settings if you want the stock one back.
                        </Text>
                      </View>
                    </LinearGradient>
                  </Pressable>
                </>
              ) : null}
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Enable Notifications</Text>
                    <Text style={styles.settingDescription}>
                      Receive daily reminders and updates
                    </Text>
                  </View>
                  <Switch
                    value={notificationsEnabled}
                    onValueChange={setNotificationsEnabled}
                    trackColor={{ false: colors.border, true: colors.primary }}
                    thumbColor={colors.surface}
                  />
                </LinearGradient>
              </View>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Focus</Text>
              <TouchableOpacity
                style={styles.settingItem}
                onPress={() => router.push('/more/phone-lock' as any)}
                accessibilityRole="button"
                accessibilityLabel="Open Phone Lock"
              >
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Phone Lock</Text>
                    <Text style={styles.settingDescription}>
                      Hardcore calls-only lock, on-track chime, daily caps
                    </Text>
                  </View>
                </LinearGradient>
              </TouchableOpacity>
              <TouchableOpacity
                style={styles.settingItem}
                onPress={() => router.push('/more/distraction-guard' as any)}
                accessibilityRole="button"
                accessibilityLabel="Open Distraction Guard"
              >
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Distraction Guard</Text>
                    <Text style={styles.settingDescription}>
                      Limit selected apps, cooldown, and opening pause
                    </Text>
                  </View>
                </LinearGradient>
              </TouchableOpacity>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Test routines</Text>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCardColumn}
                >
                  <Text style={styles.settingLabel}>Test routines</Text>
                  <Text style={styles.settingDescription}>
                    Launch the full morning or night flow with current API data. Completions are not logged as real.
                  </Text>
                  <View style={styles.choiceRow}>
                    <Pressable
                      onPress={() => router.push('/morning?testRun=1' as any)}
                      style={styles.choiceChip}
                      accessibilityRole="button"
                      accessibilityLabel="Run morning routine"
                    >
                      <Text style={styles.choiceText}>Run morning routine</Text>
                    </Pressable>
                    <Pressable
                      onPress={() => router.push('/night?testRun=1' as any)}
                      style={styles.choiceChip}
                      accessibilityRole="button"
                      accessibilityLabel="Run night routine"
                    >
                      <Text style={styles.choiceText}>Run night routine</Text>
                    </Pressable>
                  </View>
                </LinearGradient>
              </View>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Gym</Text>
              <TouchableOpacity
                style={styles.settingItem}
                onPress={() => router.push('/more/gym' as any)}
                accessibilityRole="button"
                accessibilityLabel="Open Gym workouts"
              >
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Gym</Text>
                    <Text style={styles.settingDescription}>
                      Browse and play workout videos. Separate from morning motivation clips.
                    </Text>
                  </View>
                </LinearGradient>
              </TouchableOpacity>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Motivation</Text>
              <TouchableOpacity
                style={styles.settingItem}
                onPress={() => router.push('/more/motivation' as any)}
                accessibilityRole="button"
                accessibilityLabel="Open Motivation clips"
              >
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Motivation</Text>
                    <Text style={styles.settingDescription}>
                      Import clips from a URL, reorder playlist, morning background audio
                    </Text>
                  </View>
                </LinearGradient>
              </TouchableOpacity>
              <TouchableOpacity
                style={styles.settingItem}
                onPress={() => router.push('/more/prep-items' as any)}
                accessibilityRole="button"
                accessibilityLabel="Open Prep for tomorrow"
              >
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Prep for tomorrow</Text>
                    <Text style={styles.settingDescription}>
                      Add, rename, reorder, or delete evening prep checklist items
                    </Text>
                  </View>
                </LinearGradient>
              </TouchableOpacity>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Modes</Text>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Morning voice</Text>
                    <Text style={styles.settingDescription}>
                      Off by default. When on, Morning Mode can speak each step aloud.
                    </Text>
                  </View>
                  <Switch
                    value={morningVoice}
                    onValueChange={(value) => {
                      setMorningVoice(value);
                      void setMorningTtsEnabled(value);
                      if (!value) stopMorningSpeech();
                    }}
                    trackColor={{ false: colors.border, true: colors.primary }}
                    thumbColor={colors.surface}
                    accessibilityLabel="Morning Mode voice guidance"
                  />
                </LinearGradient>
              </View>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Night voice</Text>
                    <Text style={styles.settingDescription}>
                      Off by default. When on, Night Mode can speak each step aloud.
                    </Text>
                  </View>
                  <Switch
                    value={nightVoice}
                    onValueChange={(value) => {
                      setNightVoice(value);
                      void setNightTtsEnabled(value);
                      if (!value) stopNightSpeech();
                    }}
                    trackColor={{ false: colors.border, true: colors.primary }}
                    thumbColor={colors.surface}
                    accessibilityLabel="Night Mode voice guidance"
                  />
                </LinearGradient>
              </View>
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>Integrations</Text>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Self-help tools</Text>
                    <Text style={styles.settingDescription}>{CHECK_IN_COPY.landingSupport}</Text>
                  </View>
                </LinearGradient>
              </View>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <View style={styles.settingContent}>
                    <Text style={styles.settingLabel}>Use earlier check-ins for suggestions</Text>
                    <Text style={styles.settingDescription}>
                      Off by default. When on, only your own saved entries can help rank reviewed steps. Entries are not sent to a model in this version.
                    </Text>
                  </View>
                  <Switch
                    value={usePreviousEntries}
                    onValueChange={(value) => useCheckInStore.setState({ usePreviousEntries: value })}
                    trackColor={{ false: colors.border, true: colors.primary }}
                    thumbColor={colors.surface}
                    accessibilityLabel="Use earlier check-ins for suggestions"
                  />
                </LinearGradient>
              </View>
              <CrisisCard />
            </View>

            <View style={styles.section}>
              <Text style={styles.sectionTitle}>About</Text>
              <View style={styles.settingItem}>
                <LinearGradient
                  colors={[colors.surface, colors.surface]}
                  start={{ x: 0, y: 0 }}
                  end={{ x: 1, y: 1 }}
                  style={styles.settingCard}
                >
                  <Text style={styles.settingLabel}>Version</Text>
                  <Text style={styles.settingValue}>{versionLabel}</Text>
                </LinearGradient>
              </View>
            </View>
          </View>
        </ScrollView>
      </SafeAreaView>
    </LinearGradient>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
  },
  scrollView: {
    flex: 1,
  },
  content: {
    padding: spacing.l,
  },
  section: {
    marginBottom: spacing.xl,
  },
  sectionTitle: {
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
    marginBottom: spacing.m,
    textTransform: 'uppercase',
    letterSpacing: 1,
  },
  settingItem: {
    marginBottom: spacing.m,
  },
  settingCard: {
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    borderWidth: 1,
    borderColor: colors.border,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    ...shadows.small,
  },
  settingCardColumn: {
    borderRadius: borderRadius.medium,
    padding: spacing.m,
    borderWidth: 1,
    borderColor: colors.border,
    ...shadows.small,
  },
  settingContent: {
    flex: 1,
    marginRight: spacing.m,
  },
  settingLabel: {
    fontSize: typography.fontSize.body,
    fontWeight: typography.fontWeight.semibold,
    color: colors.textPrimary,
    marginBottom: spacing.xs,
  },
  settingDescription: {
    fontSize: typography.fontSize.caption,
    color: colors.textSecondary,
  },
  settingValue: {
    fontSize: typography.fontSize.body,
    color: colors.textSecondary,
  },
  choiceRow: {
    flexDirection: 'row',
    gap: spacing.s,
    marginTop: spacing.m,
  },
  choiceChip: {
    flex: 1,
    paddingVertical: spacing.s,
    paddingHorizontal: spacing.m,
    borderRadius: borderRadius.medium,
    borderWidth: 1,
    borderColor: colors.border,
    alignItems: 'center',
  },
  choiceChipOn: {
    borderColor: colors.primary,
    backgroundColor: colors.surface,
  },
  choiceText: {
    fontSize: typography.fontSize.body,
    color: colors.textSecondary,
    fontWeight: typography.fontWeight.medium,
  },
  choiceTextOn: {
    color: colors.primary,
    fontWeight: typography.fontWeight.semibold,
  },
});
