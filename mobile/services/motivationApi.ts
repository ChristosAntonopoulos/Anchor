import axios from 'axios';
import { API_CONFIG, getApiUrl } from '../constants/apiConfig';
import type { MotivationClip } from '../types/motivation';

export { pickPlaylist } from '../utils/motivationPlaylist';

type ApiResponse<T> = { success: boolean; data: T; message?: string };

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

export async function listMotivationClips(): Promise<MotivationClip[]> {
  const res = await client.get<ApiResponse<MotivationClip[]>>('/motivation/clips');
  return Array.isArray(res.data?.data) ? res.data.data : [];
}

export function motivationStreamUrl(id: string): string {
  return getApiUrl(`/motivation/clips/${encodeURIComponent(id)}/stream`);
}
