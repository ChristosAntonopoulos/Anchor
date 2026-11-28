import { Redirect } from 'expo-router';

/**
 * Safety net: any unmatched route (stale deep link, typo) lands on home
 * instead of the Expo Router “Page could not be found” screen.
 */
export default function NotFound() {
  return <Redirect href="/(tabs)" />;
}
