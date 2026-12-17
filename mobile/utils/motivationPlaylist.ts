import type { MotivationClip } from '../types/motivation';

/** Enabled clips sorted by order. Optionally shuffle / limit for player. */
export function pickPlaylist(
  clips: MotivationClip[],
  opts?: { shuffle?: boolean; count?: number }
): MotivationClip[] {
  const enabled = clips.filter((c) => c.enabled !== false).sort((a, b) => a.order - b.order);
  let list = enabled;
  if (opts?.shuffle) {
    list = [...enabled];
    for (let i = list.length - 1; i > 0; i -= 1) {
      const j = Math.floor(Math.random() * (i + 1));
      [list[i], list[j]] = [list[j], list[i]];
    }
  }
  const n = opts?.count;
  if (typeof n === 'number' && n > 0) return list.slice(0, n);
  return list;
}
