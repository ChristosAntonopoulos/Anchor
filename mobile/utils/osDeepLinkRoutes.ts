/**
 * Pure mapping from Anchor deep links (`pos://…` or `/os/…` system paths)
 * to Expo Router paths. Used by warm Linking handlers and cold-start
 * `+native-intent` so both paths stay in sync.
 */

export const OS_DEEP_LINK_HOME = '/(tabs)';

export type OsNavMode = 'replace' | 'push';

export type OsDeepLinkTarget = {
  path: string;
  mode: OsNavMode;
  /** Route key after stripping the `os/` host prefix (e.g. `now`, `morning`). */
  route: string;
};

/** True when the string looks like an Anchor custom-scheme / OS deep link. */
export function isOsDeepLinkCandidate(input: string): boolean {
  const trimmed = input.trim();
  if (!trimmed) return false;
  if (trimmed.startsWith('pos:')) return true;
  // Expo Router may pass the path form of pos://os/now as /os/now or os/now
  if (/^\/?os(\/|$)/i.test(trimmed)) return true;
  if (/^\/\/os(\/|$)/i.test(trimmed)) return true;
  return false;
}

/**
 * Extract the route key from a deep link.
 * `pos://os/now` → `now`; `pos://os/morning` → `morning`; `/os/now` → `now`.
 */
export function osDeepLinkRouteKey(input: string): string | null {
  try {
    const raw = input.trim();
    if (!raw) return null;

    if (raw.startsWith('pos:')) {
      const parsed = new URL(raw);
      const key = `${parsed.hostname}${parsed.pathname}`.replace(/\/+$/, '').replace(/^\/+/, '');
      const route = key.replace(/^os\/?/i, '') || parsed.hostname;
      return route.toLowerCase();
    }

    // Path-like: /os/now, os/now, //os/now?x=1
    const withoutQuery = raw.split(/[?#]/, 1)[0] ?? raw;
    const key = withoutQuery.replace(/^\/+/, '').replace(/\/+$/, '');
    if (!/^os(\/|$)/i.test(key)) return null;
    const route = key.replace(/^os\/?/i, '') || 'os';
    return route.toLowerCase();
  } catch {
    return null;
  }
}

/**
 * Map a known OS deep-link route key to an Expo path + nav mode.
 * Unknown keys → home (never leave cold-start on Unmatched Route).
 */
export function targetForOsRoute(route: string): OsDeepLinkTarget {
  switch (route) {
    case 'now':
    case 'os':
    case 'pipeline':
    case '':
      return { path: OS_DEEP_LINK_HOME, mode: 'replace', route: route || 'now' };
    case 'meals':
      return { path: '/more/meals', mode: 'push', route };
    case 'block':
      return { path: '/(tabs)/schedule', mode: 'push', route };
    case 'deadlines':
      return { path: '/more/deadlines', mode: 'push', route };
    case 'review':
      return { path: '/more/weekly-review', mode: 'push', route };
    case 'tasks':
      return { path: '/(tabs)/tasks', mode: 'push', route };
    case 'discipline':
      return { path: '/(tabs)/discipline', mode: 'push', route };
    case 'morning':
      return { path: '/morning', mode: 'replace', route };
    case 'night':
      return { path: '/night', mode: 'replace', route };
    case 'motivation':
      return { path: '/motivation', mode: 'replace', route };
    case 'gym':
      return { path: '/more/gym', mode: 'push', route };
    case 'urge-rescue':
      return { path: '/urge-rescue', mode: 'replace', route };
    case 'notifications':
      return { path: '/more/notifications', mode: 'push', route };
    case 'capture':
      return { path: '/check-in/capture', mode: 'push', route };
    default:
      return { path: OS_DEEP_LINK_HOME, mode: 'replace', route };
  }
}

/**
 * Resolve any OS deep-link candidate to an Expo path.
 * Returns null when the input is not an OS deep link (leave Expo Router alone).
 */
export function resolveOsDeepLinkTarget(input: string): OsDeepLinkTarget | null {
  if (!isOsDeepLinkCandidate(input)) return null;
  const route = osDeepLinkRouteKey(input);
  if (route == null) return { path: OS_DEEP_LINK_HOME, mode: 'replace', route: 'unknown' };
  return targetForOsRoute(route);
}

/**
 * Cold-start / system-path rewrite: map OS deep links to real routes;
 * unknown OS links → home; non-OS paths pass through unchanged.
 */
function urgeRescuePathWithSource(input: string, path: string): string {
  try {
    const query = input.split('?')[1]?.split('#')[0];
    if (!query) return path;
    const source = new URLSearchParams(query).get('source');
    if (source === 'home' || source === 'lock' || source === 'overlay') {
      return `${path}?source=${source}`;
    }
  } catch {
    // ignore malformed query
  }
  return path;
}

export function rewriteSystemPath(path: string): string {
  try {
    const target = resolveOsDeepLinkTarget(path);
    if (target) {
      if (target.route === 'urge-rescue') return urgeRescuePathWithSource(path, target.path);
      return target.path;
    }
    // Non-OS path — keep as-is so normal routes still work
    return path || OS_DEEP_LINK_HOME;
  } catch {
    return OS_DEEP_LINK_HOME;
  }
}
