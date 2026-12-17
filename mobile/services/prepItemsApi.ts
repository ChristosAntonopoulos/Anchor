import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';

export type PrepItem = {
  id: string;
  title: string;
  order: number;
  enabled: boolean;
  checked: boolean;
  localDate: string;
};

export type PrepList = {
  localDate: string;
  items: PrepItem[];
  allChecked: boolean;
};

type ApiResponse<T> = { success?: boolean; data?: T; message?: string };

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

function unwrap<T>(res: { data?: ApiResponse<T> }): T {
  if (res.data?.data === undefined || res.data?.data === null) {
    throw new Error(res.data?.message || 'Prep items request failed');
  }
  return res.data.data;
}

export async function listPrepItems(date?: string): Promise<PrepList> {
  const res = await client.get<ApiResponse<PrepList>>('/prep-items', {
    params: date ? { date } : undefined,
  });
  return unwrap(res);
}

export async function createPrepItem(body: {
  title: string;
  order?: number;
  enabled?: boolean;
}): Promise<PrepItem> {
  const res = await client.post<ApiResponse<PrepItem>>('/prep-items', body);
  return unwrap(res);
}

export async function patchPrepItem(
  id: string,
  body: { title?: string; order?: number; enabled?: boolean; checked?: boolean },
  date?: string
): Promise<PrepItem> {
  const res = await client.patch<ApiResponse<PrepItem>>(`/prep-items/${id}`, body, {
    params: date ? { date } : undefined,
  });
  return unwrap(res);
}

export async function deletePrepItem(id: string): Promise<void> {
  await client.delete(`/prep-items/${id}`);
}

export async function reorderPrepItems(ids: string[]): Promise<PrepList> {
  const res = await client.post<ApiResponse<PrepList>>('/prep-items/reorder', { ids });
  return unwrap(res);
}
