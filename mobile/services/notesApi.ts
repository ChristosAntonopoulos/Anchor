import axios from 'axios';
import { API_CONFIG } from '../constants/apiConfig';
import type { CreateNoteRequest, ListNotesParams, Note, UpdateNoteRequest } from '../types/notes';
import { unwrapResponse, type ApiResponse } from '../utils/apiResponseTransformer';

const client = axios.create({
  baseURL: API_CONFIG.baseURL,
  timeout: API_CONFIG.timeout,
  headers: API_CONFIG.headers,
});

export async function listNotes(params?: ListNotesParams): Promise<Note[]> {
  const res = await client.get<ApiResponse<Note[]>>('/notes', { params });
  return unwrapResponse(res.data) || [];
}

export async function getNote(id: string): Promise<Note> {
  const res = await client.get<ApiResponse<Note>>(`/notes/${encodeURIComponent(id)}`);
  return unwrapResponse(res.data);
}

export async function createNote(request: CreateNoteRequest): Promise<Note> {
  const res = await client.post<ApiResponse<Note>>('/notes', request);
  return unwrapResponse(res.data);
}

export async function updateNote(id: string, request: UpdateNoteRequest): Promise<Note> {
  const res = await client.patch<ApiResponse<Note>>(`/notes/${encodeURIComponent(id)}`, request);
  return unwrapResponse(res.data);
}

export async function deleteNote(id: string): Promise<void> {
  const res = await client.delete<ApiResponse<unknown>>(`/notes/${encodeURIComponent(id)}`);
  unwrapResponse(res.data);
}
