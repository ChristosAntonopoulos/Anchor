export const GYM_CATEGORIES = ['kettlebell', 'full-body', 'morning', 'mobility'] as const;
export const GYM_DIFFICULTIES = ['beginner', 'intermediate', 'advanced'] as const;

export function formatGymDuration(durationSec: number): string {
  const total = Math.max(0, Math.floor(durationSec || 0));
  if (total <= 0) return '—';
  const hours = Math.floor(total / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  const seconds = total % 60;
  if (hours > 0) {
    return `${hours}:${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
  }
  return `${minutes}:${String(seconds).padStart(2, '0')}`;
}

export function formatGymMeta(parts: Array<string | undefined | null>): string {
  return parts
    .map((p) => (p ?? '').trim())
    .filter(Boolean)
    .join(' · ');
}

export function uniqueGymCategories(videos: Array<{ category?: string }>): string[] {
  const seen = new Set<string>();
  const result: string[] = [];
  for (const video of videos) {
    const category = (video.category ?? '').trim().toLowerCase();
    if (!category || seen.has(category)) continue;
    seen.add(category);
    result.push(category);
  }
  return result;
}

export function filterGymVideos<T extends { category?: string; title?: string; tags?: string[] }>(
  videos: T[],
  category: string | null,
  query: string
): T[] {
  const cat = (category ?? '').trim().toLowerCase();
  const q = query.trim().toLowerCase();
  return videos.filter((video) => {
    if (cat && (video.category ?? '').trim().toLowerCase() !== cat) return false;
    if (!q) return true;
    const hay = [video.title, video.category, ...(video.tags ?? [])]
      .map((v) => (v ?? '').toLowerCase())
      .join(' ');
    return hay.includes(q);
  });
}
