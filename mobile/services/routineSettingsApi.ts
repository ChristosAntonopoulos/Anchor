import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';

export type RoutineSettings = {
  routineReadyCooldownSec: number;
};

type ApiResponse<T> = { success?: boolean; data?: T };

const DEFAULT_COOLDOWN = 30;

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

export async function getRoutineSettings(): Promise<RoutineSettings> {
  try {
    const res = await client.get<ApiResponse<RoutineSettings>>('/routine-settings');
    const sec = res.data?.data?.routineReadyCooldownSec;
    return {
      routineReadyCooldownSec:
        typeof sec === 'number' && Number.isFinite(sec) ? Math.max(0, Math.floor(sec)) : DEFAULT_COOLDOWN,
    };
  } catch {
    return { routineReadyCooldownSec: DEFAULT_COOLDOWN };
  }
}

export async function updateRoutineSettings(
  patch: Partial<RoutineSettings>
): Promise<RoutineSettings> {
  const res = await client.put<ApiResponse<RoutineSettings>>('/routine-settings', patch);
  return res.data?.data ?? { routineReadyCooldownSec: DEFAULT_COOLDOWN };
}
