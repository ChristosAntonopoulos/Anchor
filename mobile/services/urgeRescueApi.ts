import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';
import type { UrgeRescueSettings, UrgeRescueSource, UrgeRescueSummary, UrgeRescueWin } from '../types/urgeRescue';
import { DEFAULT_URGE_WHY, localDateKey } from '../utils/urgeRescue';

type ApiResponse<T> = { success: boolean; data: T; message?: string };

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

const fallbackSummary = (): UrgeRescueSummary => ({
  whyText: DEFAULT_URGE_WHY,
  streak: 0,
  winsToday: 0,
  lastWinAt: null,
});

export async function getUrgeRescueSummary(): Promise<UrgeRescueSummary> {
  const res = await client.get<ApiResponse<UrgeRescueSummary>>('/urge-rescue', {
    params: { localDate: localDateKey() },
  });
  return res.data?.data ?? fallbackSummary();
}

export async function updateUrgeRescueWhy(whyText: string): Promise<UrgeRescueSettings> {
  const res = await client.put<ApiResponse<UrgeRescueSettings>>('/urge-rescue/settings', { whyText });
  return res.data?.data ?? { whyText };
}

export async function postUrgeRescueWin(input: {
  source: UrgeRescueSource;
  durationSeconds: number;
  completedCountdown: boolean;
}): Promise<UrgeRescueWin> {
  const res = await client.post<ApiResponse<UrgeRescueWin>>('/urge-rescue/wins', {
    localDate: localDateKey(),
    source: input.source,
    durationSeconds: input.durationSeconds,
    completedCountdown: input.completedCountdown,
  });
  if (!res.data?.data) throw new Error('Could not log Urge Rescue win.');
  return res.data.data;
}
