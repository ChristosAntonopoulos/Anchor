export type MotivationClip = {
  id: string;
  title: string;
  sourceUrl: string;
  fileName: string;
  durationSec: number;
  order: number;
  enabled: boolean;
  createdAt: string;
};

export type MotivationSettings = {
  morningBackgroundEnabled: boolean;
};
