import { NativeModules, Platform } from 'react-native';

type LauncherNative = {
  previewHome: () => Promise<boolean>;
  openEditHome: () => Promise<boolean>;
  requestHomeRole: () => Promise<boolean>;
  openHomeSettings: () => Promise<boolean>;
  isDefaultHome: () => Promise<boolean>;
  getStartPage: () => Promise<string>;
  setStartPage: (page: string) => Promise<string>;
};

const native = NativeModules.LauncherModule as LauncherNative | undefined;

export const hasLauncherModule = Platform.OS === 'android' && !!native;

export async function previewHome(): Promise<void> {
  await native?.previewHome();
}

export async function openEditHome(): Promise<void> {
  await native?.openEditHome();
}

export async function useAsHome(): Promise<void> {
  await native?.requestHomeRole();
}

export async function openSystemHomeSettings(): Promise<void> {
  await native?.openHomeSettings();
}

export async function isDefaultHome(): Promise<boolean> {
  try {
    return Boolean(await native?.isDefaultHome());
  } catch {
    return false;
  }
}
