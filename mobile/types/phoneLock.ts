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
  activeLock?: ActiveLock | null;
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
};
