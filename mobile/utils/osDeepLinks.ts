import { router } from 'expo-router';
import {
  OS_DEEP_LINK_HOME,
  resolveOsDeepLinkTarget,
  rewriteSystemPath,
} from './osDeepLinkRoutes';

export { deepLinkFromNotificationData } from './osDeepLinkData';
export {
  OS_DEEP_LINK_HOME,
  isOsDeepLinkCandidate,
  osDeepLinkRouteKey,
  resolveOsDeepLinkTarget,
  rewriteSystemPath,
  targetForOsRoute,
} from './osDeepLinkRoutes';

/**
 * Maps Anchor `pos://…` URLs to Expo Router screens.
 * Shared by Linking listeners and notification-tap handlers so opens stay single-path.
 * Unknown `pos://` links fall back to home (never leave the user on Unmatched Route).
 */
export function openOsUrl(url: string | null | undefined): boolean {
  if (!url || typeof url !== 'string' || !url.startsWith('pos:')) return false;
  try {
    const target = resolveOsDeepLinkTarget(url);
    if (!target) {
      router.replace(OS_DEEP_LINK_HOME as never);
      return true;
    }
    const path = rewriteSystemPath(url);
    if (target.mode === 'replace') {
      router.replace(path as never);
    } else {
      router.push(path as never);
    }
    return true;
  } catch {
    try {
      router.replace(OS_DEEP_LINK_HOME as never);
    } catch {
      // ignore secondary navigation failure
    }
    return false;
  }
}
