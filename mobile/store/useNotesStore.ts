import { create } from 'zustand';
import type { CreateNoteRequest, ListNotesParams, Note, UpdateNoteRequest } from '../types/notes';
import * as notesApi from '../services/notesApi';

interface NotesStore {
  notes: Note[];
  loading: boolean;
  error: string | null;
  nightOnly: boolean;
  fetchNotes: (params?: ListNotesParams) => Promise<void>;
  setNightOnly: (value: boolean) => void;
  createNote: (request: CreateNoteRequest) => Promise<Note>;
  updateNote: (id: string, request: UpdateNoteRequest) => Promise<Note>;
  deleteNote: (id: string) => Promise<void>;
  clearError: () => void;
}

export const useNotesStore = create<NotesStore>((set, get) => ({
  notes: [],
  loading: false,
  error: null,
  nightOnly: false,

  setNightOnly: (value) => {
    set({ nightOnly: value });
    void get().fetchNotes();
  },

  fetchNotes: async (params) => {
    set({ loading: true, error: null });
    try {
      const nightOnly = get().nightOnly;
      const notes = await notesApi.listNotes({
        ...params,
        source: nightOnly ? 'nightly-ritual' : params?.source,
      });
      set({ notes, loading: false });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to load notes',
        loading: false,
      });
    }
  },

  createNote: async (request) => {
    const note = await notesApi.createNote(request);
    await get().fetchNotes();
    return note;
  },

  updateNote: async (id, request) => {
    const note = await notesApi.updateNote(id, request);
    await get().fetchNotes();
    return note;
  },

  deleteNote: async (id) => {
    await notesApi.deleteNote(id);
    await get().fetchNotes();
  },

  clearError: () => set({ error: null }),
}));
