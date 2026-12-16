import { NativeModules, Platform } from 'react-native';
import type { PhoneLockPermissions } from '../types/phoneLock';

type Native = {
  getPermissionStatus(): Promise<PhoneLockPermissions>;
  openAccessibilitySettings(): Promise<boolean>;
  openUsageAccessSettings(): Promise<boolean>;
  openOverlaySettings(): Promise<boolean>;
  openNotificationSettings(): Promise<boolean>;
  syncFromApi(): Promise<{ ok: boolean; lockActive: boolean; enabled: boolean }>;
  startInstantLock(minutes: number, reason?: string): Promise<boolean>;
  unlockWithCode(code?: string): Promise<boolean>;
  apiUnlockOverride(): Promise<boolean>;
  updateConfig(json: Record<string, unknown>): Promise<boolean>;
  getCachedStatus(): Promise<{
    enabled: boolean;
    strictMode: boolean;
    lockActive: boolean;
    reason: string;
    checklistRemaining: number;
    remainingSeconds: number | null;
  }>;
};

const native: Native | undefined =
  Platform.OS === 'android' ? (NativeModules.HardcorePhoneLock as Native | undefined) : undefined;

export function hasPhoneLockNative(): boolean {
  return Boolean(native);
}

export async function getPhoneLockPermissions(): Promise<PhoneLockPermissions> {
  if (!native) {
    return {
      accessibility: false,
      usageAccess: false,
      overlay: false,
      notifications: false,
      deviceAdmin: false,
      masterArmed: false,
      lockActive: false,
    };
  }
  return native.getPermissionStatus();
}

export async function openPhoneLockAccessibilitySettings(): Promise<void> {
  await native?.openAccessibilitySettings();
}

export async function openPhoneLockUsageAccessSettings(): Promise<void> {
  await native?.openUsageAccessSettings();
}

export async function openPhoneLockOverlaySettings(): Promise<void> {
  await native?.openOverlaySettings();
}

export async function openPhoneLockNotificationSettings(): Promise<void> {
  await native?.openNotificationSettings();
}

export async function syncPhoneLockFromApi() {
  return native?.syncFromApi() ?? { ok: false, lockActive: false, enabled: false };
}

export async function startInstantPhoneLock(minutes: number, reason?: string) {
  return native?.startInstantLock(minutes, reason) ?? false;
}

export async function unlockPhoneLockWithCode(code?: string) {
  return native?.unlockWithCode(code) ?? false;
}

export async function apiUnlockPhoneLockOverride() {
  return native?.apiUnlockOverride() ?? false;
}

export async function pushPhoneLockConfig(patch: Record<string, unknown>) {
  return native?.updateConfig(patch) ?? false;
}
