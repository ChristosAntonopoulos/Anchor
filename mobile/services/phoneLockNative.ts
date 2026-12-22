import { NativeModules, Platform } from 'react-native';
import type { PhoneLockPermissions } from '../types/phoneLock';

type Native = {
  getPermissionStatus(): Promise<PhoneLockPermissions>;
  openAccessibilitySettings(): Promise<boolean>;
  openUsageAccessSettings(): Promise<boolean>;
  openOverlaySettings(): Promise<boolean>;
  openNotificationSettings(): Promise<boolean>;
  openNotificationPolicySettings?(): Promise<boolean>;
  openWriteSettings?(): Promise<boolean>;
  syncFromApi(): Promise<{ ok: boolean; lockActive: boolean; enabled: boolean }>;
  startInstantLock(minutes: number, reason?: string): Promise<boolean>;
  unlockWithCode(code?: string): Promise<boolean>;
  apiUnlockOverride(): Promise<boolean>;
  updateConfig(json: Record<string, unknown>): Promise<boolean>;
  startFocus(minutes: number): Promise<boolean>;
  endFocus(finishedNote?: string): Promise<boolean>;
  openScanKey(purpose?: string): Promise<boolean>;
  getCachedStatus(): Promise<{
    enabled: boolean;
    strictMode: boolean;
    lockActive: boolean;
    reason: string;
    checklistRemaining: number;
    remainingSeconds: number | null;
  }>;
  setRoutineLock?(active: boolean, mode?: string | null): Promise<boolean>;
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
      privateDns: false,
      deviceOwner: false,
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

export async function openPhoneLockNotificationPolicySettings(): Promise<void> {
  await native?.openNotificationPolicySettings?.();
}

export async function openPhoneLockWriteSettings(): Promise<void> {
  await native?.openWriteSettings?.();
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

export async function startNativeFocus(minutes: number) {
  return native?.startFocus(minutes) ?? false;
}

export async function endNativeFocus(finishedNote?: string) {
  return native?.endFocus(finishedNote) ?? false;
}

export async function openNativeScanKey(purpose: string = 'unlock') {
  return native?.openScanKey(purpose) ?? false;
}

/** Mandatory morning/night lock-in (Accessibility bounce + pin). */
export async function setRoutineLock(active: boolean, mode?: 'morning' | 'night'): Promise<boolean> {
  try {
    return Boolean(await native?.setRoutineLock?.(active, mode ?? null));
  } catch {
    return false;
  }
}
