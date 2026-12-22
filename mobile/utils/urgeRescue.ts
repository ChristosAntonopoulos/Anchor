export const URGE_RESCUE_SECONDS = 180;
export const DEFAULT_URGE_WHY =
  'I stay in control. This urge will pass, and I keep the life I am building.';

export function localDateKey(date = new Date()): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function formatCountdown(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const minutes = Math.floor(safe / 60);
  const seconds = safe % 60;
  return `${minutes}:${String(seconds).padStart(2, '0')}`;
}

export function breathingPrompt(elapsedSeconds: number): string {
  const phase = Math.floor(Math.max(0, elapsedSeconds) / 4) % 2;
  return phase === 0 ? 'Breathe in slowly' : 'Breathe out slowly';
}

export function coldWaterPrompt(): string {
  return 'Splash cold water on your face or wrists.';
}

export function normalizeUrgeSource(value: string | string[] | undefined): 'home' | 'lock' | 'overlay' | 'unknown' {
  const raw = Array.isArray(value) ? value[0] : value;
  if (raw === 'home' || raw === 'lock' || raw === 'overlay') return raw;
  return 'unknown';
}
