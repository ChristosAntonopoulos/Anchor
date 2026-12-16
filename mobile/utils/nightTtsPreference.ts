/**
 * Night Mode voice (TTS). Off by default — Chris prefers silence.
 * Persists via native SharedPreferences when available.
 */
import { NativeModules, Platform } from 'react-native';

type NightNativePrefs = {
  getTtsEnabled?: () => Promise<boolean>;
  setTtsEnabled?: (enabled: boolean) => Promise<boolean>;
};

const native = NativeModules.NightModeModule as NightNativePrefs | undefined;

let cached = false;
let hydrated = false;

export function isNightTtsEnabled(): boolean {
  return cached;
}

export async function hydrateNightTtsPreference(): Promise<boolean> {
  if (Platform.OS === 'android' && native?.getTtsEnabled) {
    try {
      cached = Boolean(await native.getTtsEnabled());
      hydrated = true;
      return cached;
    } catch {
      // fall through
    }
  }
  hydrated = true;
  return cached;
}

export async function setNightTtsEnabled(enabled: boolean): Promise<boolean> {
  cached = enabled;
  hydrated = true;
  if (Platform.OS === 'android' && native?.setTtsEnabled) {
    try {
      await native.setTtsEnabled(enabled);
    } catch {
      // local cache still updated
    }
  }
  return cached;
}

export function nightTtsHydrated(): boolean {
  return hydrated;
}
