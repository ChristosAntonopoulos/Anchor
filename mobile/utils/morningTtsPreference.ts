/**
 * Morning Mode voice (TTS). Off by default — Chris prefers silence.
 * Persists via native SharedPreferences when available.
 */
import { NativeModules, Platform } from 'react-native';

type MorningNativePrefs = {
  getTtsEnabled?: () => Promise<boolean>;
  setTtsEnabled?: (enabled: boolean) => Promise<boolean>;
};

const native = NativeModules.MorningModeModule as MorningNativePrefs | undefined;

let cached = false;
let hydrated = false;

export function isMorningTtsEnabled(): boolean {
  return cached;
}

export async function hydrateMorningTtsPreference(): Promise<boolean> {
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

export async function setMorningTtsEnabled(enabled: boolean): Promise<boolean> {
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

export function morningTtsHydrated(): boolean {
  return hydrated;
}
