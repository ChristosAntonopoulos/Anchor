export type NoteSource = 'nightly-ritual' | 'voice' | 'manual' | string;

export interface Note {
  id: string;
  localDate: string;
  text: string;
  source: NoteSource;
  linkedTaskId?: string | null;
  tags: string[];
  createdAt: string;
  updatedAt?: string | null;
}

export interface CreateNoteRequest {
  localDate: string;
  text: string;
  source?: NoteSource;
  linkedTaskId?: string | null;
  tags?: string[];
}

export interface UpdateNoteRequest {
  localDate?: string;
  text?: string;
  source?: NoteSource;
  linkedTaskId?: string | null;
  clearLinkedTask?: boolean;
  tags?: string[];
}

export interface ListNotesParams {
  from?: string;
  to?: string;
  source?: string;
  linkedTaskId?: string;
}
