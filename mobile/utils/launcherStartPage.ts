/**
 * Which launcher page opens as home (Home vs Developer).
 * Persisted in native SharedPreferences via LauncherModule.
 */
import { NativeModules, Platform } from 'react-native';

export type LauncherStartPage = 'home' | 'developer';

type LauncherNative = {
  getStartPage?: () => Promise<string>;
  setStartPage?: (page: string) => Promise<string>;
};

const native = NativeModules.LauncherModule as LauncherNative | undefined;

let cached: LauncherStartPage = 'home';

function normalize(raw: unknown): LauncherStartPage {
  return raw === 'developer' ? 'developer' : 'home';
}

export function getLauncherStartPage(): LauncherStartPage {
  return cached;
}

export async function hydrateLauncherStartPage(): Promise<LauncherStartPage> {
  if (Platform.OS === 'android' && native?.getStartPage) {
    try {
      cached = normalize(await native.getStartPage());
      return cached;
    } catch {
      // fall through
    }
  }
  return cached;
}

export async function setLauncherStartPage(page: LauncherStartPage): Promise<LauncherStartPage> {
  cached = normalize(page);
  if (Platform.OS === 'android' && native?.setStartPage) {
    try {
      cached = normalize(await native.setStartPage(cached));
    } catch {
      // local cache still updated
    }
  }
  return cached;
}
