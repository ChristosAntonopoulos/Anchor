/** Format minutes-from-midnight as HH:MM. */
export function formatMinutes(minutes: number): string {
  const m = ((minutes % (24 * 60)) + 24 * 60) % (24 * 60);
  const h = Math.floor(m / 60);
  const mm = m % 60;
  return `${String(h).padStart(2, '0')}:${String(mm).padStart(2, '0')}`;
}

export function parseHhMm(value: string, fallbackMinutes: number): number {
  const parts = value.trim().split(':');
  if (parts.length < 2) return fallbackMinutes;
  const h = Number(parts[0]);
  const m = Number(parts[1]);
  if (!Number.isFinite(h) || !Number.isFinite(m)) return fallbackMinutes;
  return Math.min(23, Math.max(0, Math.floor(h))) * 60 + Math.min(59, Math.max(0, Math.floor(m)));
}

export function dayLabels(activeDays: number[]): string {
  const names = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
  if (!activeDays?.length) return 'Every day';
  return activeDays.map((d) => names[d] ?? String(d)).join(', ');
}
