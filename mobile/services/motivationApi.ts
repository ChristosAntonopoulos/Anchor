import axios from 'axios';
import { API_CONFIG, getApiUrl } from '../constants/apiConfig';
import type { MotivationClip, MotivationSettings } from '../types/motivation';

export { pickPlaylist } from '../utils/motivationPlaylist';

type ApiResponse<T> = { success: boolean; data: T; message?: string };

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

/** Longer timeout for yt-dlp import. */
const fromUrlClient = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: 180_000,
  headers: API_CONFIG.headers,
});

export async function listMotivationClips(): Promise<MotivationClip[]> {
  const res = await client.get<ApiResponse<MotivationClip[]>>('/motivation/clips');
  return Array.isArray(res.data?.data) ? res.data.data : [];
}

export function motivationStreamUrl(id: string): string {
  return getApiUrl(`/motivation/clips/${encodeURIComponent(id)}/stream`);
}

export async function createMotivationClipFromUrl(
  url: string,
  title?: string
): Promise<MotivationClip> {
  const res = await fromUrlClient.post<ApiResponse<MotivationClip>>('/motivation/clips/from-url', {
    url,
    title: title?.trim() ? title.trim() : undefined,
  });
  if (!res.data?.data) {
    const msg =
      (res.data as { message?: string } | undefined)?.message ||
      'Import failed.';
    throw new Error(msg);
  }
  return res.data.data;
}

export async function patchMotivationClip(
  id: string,
  patch: { title?: string; order?: number; enabled?: boolean }
): Promise<MotivationClip> {
  const res = await client.patch<ApiResponse<MotivationClip>>(
    `/motivation/clips/${encodeURIComponent(id)}`,
    patch
  );
  if (!res.data?.data) throw new Error('Update failed.');
  return res.data.data;
}

export async function deleteMotivationClip(id: string): Promise<void> {
  await client.delete(`/motivation/clips/${encodeURIComponent(id)}`);
}

export async function reorderMotivationClips(ids: string[]): Promise<MotivationClip[]> {
  const res = await client.post<ApiResponse<MotivationClip[]>>('/motivation/clips/reorder', { ids });
  return Array.isArray(res.data?.data) ? res.data.data : [];
}

export async function getMotivationSettings(): Promise<MotivationSettings> {
  const res = await client.get<ApiResponse<MotivationSettings>>('/motivation/settings');
  return res.data?.data ?? { morningBackgroundEnabled: true };
}

export async function updateMotivationSettings(
  patch: Partial<MotivationSettings>
): Promise<MotivationSettings> {
  const res = await client.put<ApiResponse<MotivationSettings>>('/motivation/settings', patch);
  return res.data?.data ?? { morningBackgroundEnabled: true };
}

/** Map axios/API errors to a short user-facing string. */
export function motivationFromUrlErrorMessage(err: unknown): string {
  const ax = err as {
    response?: { status?: number; data?: { message?: string; code?: string } };
    message?: string;
  };
  const data = ax.response?.data;
  if (data?.message) return data.message;
  if (ax.response?.status === 400) return 'That URL is blocked or invalid.';
  if (ax.response?.status === 422) return 'This video cannot be imported.';
  if (typeof ax.message === 'string' && ax.message) return ax.message;
  return 'Import failed.';
}
