import { rewriteSystemPath } from '../utils/osDeepLinkRoutes';

/**
 * Cold-start deep links arrive here before Expo Router resolves a screen.
 * Without this, `pos://os/now` becomes Unmatched Route `/os/now`.
 * Warm opens still go through Linking → openOsUrl; this keeps cold start aligned.
 */
export function redirectSystemPath({
  path,
}: {
  path: string;
  initial: boolean;
}): string {
  try {
    return rewriteSystemPath(path);
  } catch {
    return '/(tabs)';
  }
}
