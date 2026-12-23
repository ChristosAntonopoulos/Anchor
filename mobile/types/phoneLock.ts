export type PhoneLockAllowlistEntry = {
  packageName: string;
  label: string;
  builtin: boolean;
};

export type ScheduleWindow = {
  enabled: boolean;
  startMinutes: number;
  endMinutes: number;
  activeDays: number[];
};

export type ToggleSchedule = {
  enabled: boolean;
  startMinutes: number;
  endMinutes: number;
};

export type OnTrackSettings = {
  enabled: boolean;
  startMinutes: number;
  endMinutes: number;
  activeDays: number[];
  intervalMinutes: number;
  missThreshold: number;
  lockMinutesAfterMiss: number;
  missAfterSeconds: number;
};

export type DailyAppCap = {
  id: string;
  packageName: string;
  label: string;
  minutesPerDay: number;
};

export type EmergencyEscape = {
  holdSeconds: number;
  code: string;
};

export type PhysicalKeySettings = {
  enabled: boolean;
  requireForUnlock: boolean;
  requireForLoosen: boolean;
  allowEmergencyEscape: boolean;
};

export type CoolingOffSettings = {
  enabled: boolean;
  days: number;
};

export type EmergencyPassSettings = {
  enabled: boolean;
  minutes: number;
  perWeek: number;
};

export type MissionAlarmSettings = {
  enabled: boolean;
  alarmMinutes: number;
  reRingMinutes: number;
  soundSeconds: number;
};

export type FocusSessionSettings = {
  enabled: boolean;
  defaultMinutes: number;
};

export type FrictionSettings = {
  enabled: boolean;
  baseWaitSeconds: number;
  incrementSeconds: number;
  maxWaitSeconds: number;
  frictionPackages: string[];
  dailyDeviceUnlockCap: number;
  dailyAppOpenCap: number;
  enforceCaps: boolean;
};

export type HabitPriceSettings = {
  enabled: boolean;
  bedtimeEarlierMinutes: number;
  capsPercentReduction: number;
  eodMinutes: number;
};

export type WindDownSettings = {
  enabled: boolean;
  startMinutes: number;
  endMinutes: number;
  dnd: boolean;
  dim: boolean;
  greyscale: boolean;
  dimBrightness: number;
};

export type ActiveLock = {
  active: boolean;
  reason: string;
  source: string;
  startedAtUtc: string;
  endsAtUtc?: string | null;
  untilChecklistDone: boolean;
  manualOverrideUnlock: boolean;
  remainingSeconds?: number | null;
};

export type ActiveFocus = {
  sessionId: string;
  active: boolean;
  startedAtUtc: string;
  endsAtUtc: string;
  minutes: number;
  remainingSeconds?: number | null;
};

export type PendingChange = {
  id: string;
  summary: string;
  patchJson: string;
  queuedAtUtc: string;
  appliesAtUtc: string;
  countdownSeconds?: number | null;
  status: string;
};

export type Consequence = {
  localDate: string;
  sourceDate: string;
  missedHabits: string[];
  missedChecklist: string[];
  bedtimeEarlierMinutes: number;
  capsPercentReduction: number;
  summary: string;
  active: boolean;
};

export type DailyCounters = {
  localDate: string;
  deviceUnlocks: number;
  deviceUnlockCap: number;
  appOpens: Record<string, number>;
  appOpenCap: number;
  lockTriggered: boolean;
};

export type MissionAlarmStatus = {
  enabled: boolean;
  alarmMinutes: number;
  ackedToday: boolean;
  ringing: boolean;
  localDate: string;
  reRingMinutes: number;
  soundSeconds: number;
};

export type WindDownCapability = {
  inWindow: boolean;
  enabled: boolean;
  dndAvailable: boolean;
  dimAvailable: boolean;
  greyscaleAvailable: boolean;
  missing: string[];
  settings: WindDownSettings;
};

export type PhoneLockKey = {
  id: string;
  kind: string;
  label: string;
  tokenHint: string;
  active: boolean;
  createdAt: string;
  rotatedAtUtc?: string | null;
};

export type PrintableQr = {
  keyId: string;
  payload: string;
  qrImageUrl: string;
  label: string;
};

export type EmergencyPassStatus = {
  enabled: boolean;
  weekKey: string;
  usedCount: number;
  perWeek: number;
  minutes: number;
  available: boolean;
  log: Array<{
    id: string;
    weekKey: string;
    usedAtUtc: string;
    minutes: number;
    source: string;
    note?: string | null;
  }>;
};

export type ConfigUpdateResult = {
  config: PhoneLockConfig;
  pending: PendingChange[];
  appliedImmediately: string[];
  queuedLoosen: string[];
  requiresPhysicalKey: boolean;
};

export type PhoneLockConfig = {
  id: string;
  enabled: boolean;
  strictMode: boolean;
  timezone: string;
  allowlist: PhoneLockAllowlistEntry[];
  bedtime: ScheduleWindow;
  morningUntilChecklist: ToggleSchedule;
  onTrack: OnTrackSettings;
  dailyCaps: DailyAppCap[];
  dailyCapResetTime: string;
  emergency: EmergencyEscape;
  physicalKey: PhysicalKeySettings;
  coolingOff: CoolingOffSettings;
  emergencyPass: EmergencyPassSettings;
  missionAlarm: MissionAlarmSettings;
  focusSession: FocusSessionSettings;
  friction: FrictionSettings;
  habitPrice: HabitPriceSettings;
  windDown: WindDownSettings;
  activeLock?: ActiveLock | null;
  activeFocus?: ActiveFocus | null;
  pending?: PendingChange[];
  todayConsequence?: Consequence | null;
  bannedInstall?: BannedInstallSettings;
  adultBlock?: AdultBlockSettings;
  privateDns?: PrivateDnsSettings;
  overrideExit?: OverrideExitSettings;
  problematicApps?: ProblematicAppsSettings;
};

export type BannedInstallPackage = {
  packageName: string;
  label: string;
  aliases?: string[];
  playSearchTerms?: string[];
  enabled: boolean;
  builtin: boolean;
};

export type BannedInstallSettings = {
  enabled: boolean;
  autoRemove: boolean;
  packages: BannedInstallPackage[];
};

export type AdultBlockSettings = {
  enabled: boolean;
  domains: string[];
  keywords: string[];
  browserPackages: string[];
};

export type ProblematicAppPackage = {
  packageName: string;
  label: string;
  aliases?: string[];
  enabled: boolean;
  builtin: boolean;
};

export type ProblematicAppsSettings = {
  enabled: boolean;
  packages: ProblematicAppPackage[];
};

export type PrivateDnsSettings = {
  enabled: boolean;
  hostname: string;
  provider: string;
};

export type OverrideExitSettings = {
  enabled: boolean;
  chordHoldMs: number;
  hiddenHoldMs: number;
  countdownSeconds: number;
  pausePhrase: string;
  releasePhrase: string;
  tempPauseMinutes: number;
  maxPausesPerDay: number;
  permanentCoolingHours: number;
};

export type PhoneLockStatus = {
  lockActive: boolean;
  reason: string;
  source: string;
  remainingSeconds?: number | null;
  untilChecklistDone: boolean;
  checklistRemaining: number;
  checklistTitles: string[];
  strictMode: boolean;
  enabled: boolean;
  allowlistPackages: string[];
  capLockedPackages: string[];
  emergency: EmergencyEscape;
  onTrack: OnTrackSettings;
  localDate: string;
  timezone: string;
  physicalKey?: PhysicalKeySettings;
  coolingOff?: CoolingOffSettings;
  emergencyPass?: EmergencyPassSettings;
  missionAlarm?: MissionAlarmSettings;
  focusSession?: FocusSessionSettings;
  friction?: FrictionSettings;
  habitPrice?: HabitPriceSettings;
  windDown?: WindDownSettings;
  activeFocus?: ActiveFocus | null;
  pending?: PendingChange[];
  todayConsequence?: Consequence | null;
  counters?: DailyCounters | null;
  missionAlarmStatus?: MissionAlarmStatus | null;
  requirePhysicalKeyForUnlock?: boolean;
  windDownStatus?: WindDownCapability | null;
  bannedInstall?: BannedInstallSettings;
  adultBlock?: AdultBlockSettings;
  privateDns?: PrivateDnsSettings;
  overrideExit?: OverrideExitSettings;
  overridePauseActive?: boolean;
  overridePauseUntilUtc?: string | null;
};

export type OnTrackCheckIn = {
  id: string;
  localDate: string;
  promptId: string;
  answer: 'yes' | 'no' | 'miss' | string;
  shownAtUtc?: string | null;
  answeredAtUtc: string;
  triggeredLock: boolean;
};

export type OnTrackScore = {
  localDate: string;
  yesCount: number;
  noCount: number;
  missCount: number;
  total: number;
  scorePercent: number;
  consecutiveMisses: number;
};

export type UsageVsCap = {
  localDate: string;
  dailyCapResetTime: string;
  apps: Array<{
    capId: string;
    packageName: string;
    label: string;
    minutesPerDay: number;
    usedMinutes: number;
    remainingMinutes: number;
    capHit: boolean;
  }>;
};

export type PhoneLockPermissions = {
  accessibility: boolean;
  usageAccess: boolean;
  overlay: boolean;
  notifications: boolean;
  deviceAdmin: boolean;
  masterArmed: boolean;
  lockActive: boolean;
  nfc?: boolean;
  exactAlarm?: boolean;
  writeSettings?: boolean;
  notificationPolicy?: boolean;
  camera?: boolean;
  physicalKeyEnabled?: boolean;
  focusActive?: boolean;
  missionAlarmEnabled?: boolean;
  privateDns?: boolean;
  deviceOwner?: boolean;
  privateDnsHostname?: string;
  deviceOwnerAdb?: string;
  tamperActive?: boolean;
  heartbeatFresh?: boolean;
};
