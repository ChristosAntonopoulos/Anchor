import axios from 'axios';
import { API_CONFIG, getApiUrl } from '../constants/apiConfig';
import type { GymVideo, GymVideoPatch, GymVideoUpload } from '../types/gym';

type ApiResponse<T> = { success: boolean; data: T; message?: string };

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

/** Long timeout for 20–45 min workout MP4 uploads (~100–350 MB). */
const uploadClient = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: 30 * 60 * 1000,
  headers: {
    ...(API_CONFIG.anchorApiKey ? { 'X-Anchor-Key': API_CONFIG.anchorApiKey } : {}),
  },
});

export async function listGymVideos(): Promise<GymVideo[]> {
  const res = await client.get<ApiResponse<GymVideo[]>>('/gym/videos');
  return Array.isArray(res.data?.data) ? res.data.data : [];
}

export async function getGymVideo(id: string): Promise<GymVideo> {
  const res = await client.get<ApiResponse<GymVideo>>(`/gym/videos/${encodeURIComponent(id)}`);
  if (!res.data?.data) throw new Error('Video not found.');
  return res.data.data;
}

export function gymStreamUrl(id: string): string {
  return getApiUrl(`/gym/videos/${encodeURIComponent(id)}/stream`);
}

export function gymStreamHeaders(): Record<string, string> {
  return API_CONFIG.anchorApiKey ? { 'X-Anchor-Key': API_CONFIG.anchorApiKey } : {};
}

export async function uploadGymVideo(
  input: GymVideoUpload,
  onProgress?: (ratio: number) => void
): Promise<GymVideo> {
  const form = new FormData();
  form.append('title', input.title.trim());
  form.append('category', input.category.trim());
  form.append('tags', input.tags.trim());
  form.append('difficulty', input.difficulty.trim());
  form.append('durationSec', String(Math.max(0, Math.round(input.durationSec || 0))));
  form.append('description', input.description.trim());
  form.append('file', {
    uri: input.uri,
    name: input.fileName || 'workout.mp4',
    type: input.mimeType || 'video/mp4',
  } as unknown as Blob);

  const res = await uploadClient.post<ApiResponse<GymVideo>>('/gym/videos', form, {
    onUploadProgress: (event) => {
      if (!onProgress || !event.total) return;
      onProgress(Math.min(1, event.loaded / event.total));
    },
  });
  if (!res.data?.data) {
    const msg = (res.data as { message?: string } | undefined)?.message || 'Upload failed.';
    throw new Error(msg);
  }
  return res.data.data;
}

export async function patchGymVideo(id: string, patch: GymVideoPatch): Promise<GymVideo> {
  const res = await client.patch<ApiResponse<GymVideo>>(
    `/gym/videos/${encodeURIComponent(id)}`,
    patch
  );
  if (!res.data?.data) throw new Error('Update failed.');
  return res.data.data;
}

export async function deleteGymVideo(id: string): Promise<void> {
  await client.delete(`/gym/videos/${encodeURIComponent(id)}`);
}

export function gymUploadErrorMessage(err: unknown): string {
  const ax = err as {
    response?: { status?: number; data?: { message?: string } };
    message?: string;
  };
  const data = ax.response?.data;
  if (data?.message) return data.message;
  if (ax.response?.status === 413) return 'That video is too large to upload.';
  if (typeof ax.message === 'string' && ax.message) return ax.message;
  return 'Upload failed.';
}
