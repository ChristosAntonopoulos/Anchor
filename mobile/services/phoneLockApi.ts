import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';
import { unwrapResponse, type ApiResponse } from '../utils/apiResponseTransformer';
import type {
  DailyAppCap,
  OnTrackCheckIn,
  OnTrackScore,
  PhoneLockAllowlistEntry,
  PhoneLockConfig,
  PhoneLockStatus,
  UsageVsCap,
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
  const res = await client.put<ApiResponse<PhoneLockConfig>>('/phone-lock/config', patch);
  return unwrapResponse(res.data);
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
