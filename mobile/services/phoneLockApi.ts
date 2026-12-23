import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';
import { unwrapResponse, type ApiResponse } from '../utils/apiResponseTransformer';
import type {
  ActiveFocus,
  ConfigUpdateResult,
  Consequence,
  DailyAppCap,
  DailyCounters,
  EmergencyPassStatus,
  MissionAlarmStatus,
  OnTrackCheckIn,
  OnTrackScore,
  PendingChange,
  PhoneLockAllowlistEntry,
  PhoneLockConfig,
  PhoneLockKey,
  PhoneLockStatus,
  PrintableQr,
  UsageVsCap,
  WindDownCapability,
  BannedInstallSettings,
  AdultBlockSettings,
  PrivateDnsSettings,
  OverrideExitSettings,
  ProblematicAppsSettings,
} from '../types/phoneLock';

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

export async function fetchPhoneLockConfig(): Promise<PhoneLockConfig> {
  const res = await client.get<ApiResponse<PhoneLockConfig>>('/phone-lock/config');
  return unwrapResponse(res.data);
}

export async function updatePhoneLockConfig(
  patch: Record<string, unknown>
): Promise<PhoneLockConfig> {
  const res = await client.put<ApiResponse<ConfigUpdateResult | PhoneLockConfig>>(
    '/phone-lock/config',
    patch
  );
  const data = unwrapResponse(res.data) as ConfigUpdateResult | PhoneLockConfig;
  if (data && typeof data === 'object' && 'config' in data) {
    return (data as ConfigUpdateResult).config;
  }
  return data as PhoneLockConfig;
}

export async function updatePhoneLockConfigDetailed(
  patch: Record<string, unknown>
): Promise<ConfigUpdateResult> {
  const res = await client.put<ApiResponse<ConfigUpdateResult>>('/phone-lock/config', patch);
  const data = unwrapResponse(res.data);
  if (data && typeof data === 'object' && 'config' in data) return data;
  return {
    config: data as unknown as PhoneLockConfig,
    pending: [],
    appliedImmediately: [],
    queuedLoosen: [],
    requiresPhysicalKey: false,
  };
}

export async function fetchPhoneLockStatus(): Promise<PhoneLockStatus> {
  const res = await client.get<ApiResponse<PhoneLockStatus>>('/phone-lock/status');
  return unwrapResponse(res.data);
}

export async function manualPhoneLock(body: {
  reason?: string;
  minutes?: number;
  source?: string;
  untilChecklistDone?: boolean;
}): Promise<PhoneLockStatus> {
  const res = await client.post<ApiResponse<PhoneLockStatus>>('/phone-lock/lock', body);
  return unwrapResponse(res.data);
}

export async function manualPhoneUnlock(body: {
  override?: boolean;
  code?: string;
  source?: string;
  keyToken?: string;
}): Promise<PhoneLockStatus> {
  const res = await client.post<ApiResponse<PhoneLockStatus>>('/phone-lock/unlock', body);
  return unwrapResponse(res.data);
}

export async function fetchAllowlist(): Promise<PhoneLockAllowlistEntry[]> {
  const res = await client.get<ApiResponse<PhoneLockAllowlistEntry[]>>('/phone-lock/allowlist');
  return unwrapResponse(res.data) || [];
}

export async function replaceAllowlist(
  packages: PhoneLockAllowlistEntry[]
): Promise<PhoneLockAllowlistEntry[]> {
  const res = await client.put<ApiResponse<PhoneLockAllowlistEntry[]>>('/phone-lock/allowlist', {
    packages,
  });
  return unwrapResponse(res.data) || [];
}

export async function upsertAllowlistEntry(entry: {
  packageName: string;
  label?: string;
}): Promise<PhoneLockAllowlistEntry[]> {
  const res = await client.post<ApiResponse<PhoneLockAllowlistEntry[]>>(
    '/phone-lock/allowlist',
    entry
  );
  return unwrapResponse(res.data) || [];
}

export async function deleteAllowlistEntry(packageName: string): Promise<PhoneLockAllowlistEntry[]> {
  const res = await client.delete<ApiResponse<PhoneLockAllowlistEntry[]>>(
    `/phone-lock/allowlist/${encodeURIComponent(packageName)}`
  );
  return unwrapResponse(res.data) || [];
}

export async function fetchCaps(): Promise<DailyAppCap[]> {
  const res = await client.get<ApiResponse<DailyAppCap[]>>('/phone-lock/caps');
  return unwrapResponse(res.data) || [];
}

export async function upsertCap(body: {
  packageName: string;
  label?: string;
  minutesPerDay: number;
}): Promise<DailyAppCap> {
  const res = await client.post<ApiResponse<DailyAppCap>>('/phone-lock/caps', body);
  return unwrapResponse(res.data);
}

export async function deleteCap(id: string): Promise<DailyAppCap[]> {
  const res = await client.delete<ApiResponse<DailyAppCap[]>>(`/phone-lock/caps/${id}`);
  return unwrapResponse(res.data) || [];
}

export async function fetchOnTrackLog(date?: string): Promise<OnTrackCheckIn[]> {
  const q = date ? `?date=${encodeURIComponent(date)}` : '';
  const res = await client.get<ApiResponse<OnTrackCheckIn[]>>(`/phone-lock/on-track/log${q}`);
  return unwrapResponse(res.data) || [];
}

export async function fetchOnTrackScore(date?: string): Promise<OnTrackScore> {
  const q = date ? `?date=${encodeURIComponent(date)}` : '';
  const res = await client.get<ApiResponse<OnTrackScore>>(`/phone-lock/on-track/score${q}`);
  return unwrapResponse(res.data);
}

export async function fetchUsageVsCap(date?: string): Promise<UsageVsCap> {
  const q = date ? `?date=${encodeURIComponent(date)}` : '';
  const res = await client.get<ApiResponse<UsageVsCap>>(`/phone-lock/usage${q}`);
  return unwrapResponse(res.data);
}

export async function fetchPhoneLockKeys(): Promise<PhoneLockKey[]> {
  const res = await client.get<ApiResponse<PhoneLockKey[]>>('/phone-lock/keys');
  return unwrapResponse(res.data) || [];
}

export async function registerPhoneLockKey(body: {
  kind: 'qr' | 'nfc';
  label?: string;
  token?: string;
}): Promise<PhoneLockKey> {
  const res = await client.post<ApiResponse<PhoneLockKey>>('/phone-lock/keys', body);
  return unwrapResponse(res.data);
}

export async function rotatePhoneLockKey(id: string): Promise<PhoneLockKey> {
  const res = await client.post<ApiResponse<PhoneLockKey>>(`/phone-lock/keys/${id}/rotate`);
  return unwrapResponse(res.data);
}

export async function deletePhoneLockKey(id: string): Promise<PhoneLockKey[]> {
  const res = await client.delete<ApiResponse<PhoneLockKey[]>>(`/phone-lock/keys/${id}`);
  return unwrapResponse(res.data) || [];
}

export async function fetchPrintableQr(keyId?: string): Promise<PrintableQr> {
  const q = keyId ? `?keyId=${encodeURIComponent(keyId)}` : '';
  const res = await client.get<ApiResponse<PrintableQr>>(`/phone-lock/keys/printable-qr${q}`);
  return unwrapResponse(res.data);
}

export async function fetchPendingChanges(): Promise<PendingChange[]> {
  const res = await client.get<ApiResponse<PendingChange[]>>('/phone-lock/pending');
  return unwrapResponse(res.data) || [];
}

export async function cancelPendingChange(id: string): Promise<PendingChange[]> {
  const res = await client.post<ApiResponse<PendingChange[]>>(`/phone-lock/pending/${id}/cancel`);
  return unwrapResponse(res.data) || [];
}

export async function fetchEmergencyPassStatus(): Promise<EmergencyPassStatus> {
  const res = await client.get<ApiResponse<EmergencyPassStatus>>('/phone-lock/emergency-pass');
  return unwrapResponse(res.data);
}

export async function useEmergencyPass(body?: {
  note?: string;
  source?: string;
  override?: boolean;
}): Promise<PhoneLockStatus> {
  const res = await client.post<ApiResponse<PhoneLockStatus>>(
    '/phone-lock/emergency-pass',
    body ?? {}
  );
  return unwrapResponse(res.data);
}

export async function startFocusSession(minutes?: number): Promise<ActiveFocus> {
  const res = await client.post<ApiResponse<ActiveFocus>>('/phone-lock/focus/start', {
    minutes,
  });
  return unwrapResponse(res.data);
}

export async function endFocusSession(finishedNote?: string): Promise<ActiveFocus | null> {
  const res = await client.post<ApiResponse<ActiveFocus | null>>('/phone-lock/focus/end', {
    finishedNote,
  });
  return unwrapResponse(res.data);
}

export async function fetchConsequence(): Promise<Consequence | null> {
  const res = await client.get<ApiResponse<Consequence | null>>('/phone-lock/consequences');
  return unwrapResponse(res.data);
}

export async function fetchMissionAlarmStatus(): Promise<MissionAlarmStatus> {
  const res = await client.get<ApiResponse<MissionAlarmStatus>>('/phone-lock/mission-alarm');
  return unwrapResponse(res.data);
}

export async function fetchCounters(): Promise<DailyCounters> {
  const res = await client.get<ApiResponse<DailyCounters>>('/phone-lock/counters');
  return unwrapResponse(res.data);
}

export async function reportWindDownCapability(body: {
  dndAvailable: boolean;
  dimAvailable: boolean;
  greyscaleAvailable: boolean;
  missing?: string[];
}): Promise<WindDownCapability> {
  const res = await client.post<ApiResponse<WindDownCapability>>(
    '/phone-lock/wind-down/capability',
    body
  );
  return unwrapResponse(res.data);
}

export async function fetchDeviceGuard(): Promise<{
  bannedInstall: BannedInstallSettings;
  adultBlock: AdultBlockSettings;
  privateDns?: PrivateDnsSettings;
  overrideExit?: OverrideExitSettings;
  problematicApps?: ProblematicAppsSettings;
}> {
  const res = await client.get<
    ApiResponse<{
      bannedInstall: BannedInstallSettings;
      adultBlock: AdultBlockSettings;
      privateDns?: PrivateDnsSettings;
      overrideExit?: OverrideExitSettings;
      problematicApps?: ProblematicAppsSettings;
    }>
  >('/phone-lock/guard');
  return unwrapResponse(res.data);
}

export async function updateBannedInstall(
  patch: Record<string, unknown>
): Promise<BannedInstallSettings> {
  const res = await client.put<ApiResponse<BannedInstallSettings>>('/phone-lock/banned-install', patch);
  return unwrapResponse(res.data);
}

export async function updateAdultBlock(patch: Record<string, unknown>): Promise<AdultBlockSettings> {
  const res = await client.put<ApiResponse<AdultBlockSettings>>('/phone-lock/adult-block', patch);
  return unwrapResponse(res.data);
}

export async function updatePrivateDns(patch: Record<string, unknown>): Promise<PrivateDnsSettings> {
  const res = await client.put<ApiResponse<PrivateDnsSettings>>('/phone-lock/private-dns', patch);
  return unwrapResponse(res.data);
}

export async function updateOverrideExit(patch: Record<string, unknown>): Promise<OverrideExitSettings> {
  const res = await client.put<ApiResponse<OverrideExitSettings>>('/phone-lock/override-exit', patch);
  return unwrapResponse(res.data);
}
