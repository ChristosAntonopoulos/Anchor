import { useEffect } from 'react';
import { Linking } from 'react-native';
import { openOsUrl } from '../utils/osDeepLinks';

/**
 * Warm deep links (app already running): Linking url events → openOsUrl.
 * Cold start is owned by `app/+native-intent.tsx` (`redirectSystemPath`) so
 * Expo Router never lands on Unmatched Route for `pos://os/now` before JS mounts.
 * Do not also call getInitialURL here — that would double-push after native-intent.
 */
export function useOsDeepLinks() {
  useEffect(() => {
    const sub = Linking.addEventListener('url', ({ url }) => openOsUrl(url));
    return () => sub.remove();
  }, []);
}
