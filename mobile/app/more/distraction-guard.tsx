import { Redirect } from 'expo-router';

/** Distraction Guard enforcement now lives on Phone Lock. */
export default function DistractionGuardRedirect() {
  return <Redirect href="/more/phone-lock" />;
}
