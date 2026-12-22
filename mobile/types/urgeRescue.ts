export type UrgeRescueSource = 'home' | 'lock' | 'overlay' | 'unknown';

export type UrgeRescueSettings = {
  whyText: string;
};

export type UrgeRescueSummary = {
  whyText: string;
  streak: number;
  winsToday: number;
  lastWinAt: string | null;
};

export type UrgeRescueWin = {
  id: string;
  localDate: string;
  source: string;
  durationSeconds: number;
  completedCountdown: boolean;
  whySnapshot: string;
  createdAt: string;
  streak: number;
};
