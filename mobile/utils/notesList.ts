import type { Note } from '../types/notes';

export function isNightNote(note: Note): boolean {
  return note.source === 'nightly-ritual';
}

/** Group notes by localDate, newest date first. Preserves input order within a day. */
export function groupNotesByDate(notes: Note[]): Array<[string, Note[]]> {
  const map = new Map<string, Note[]>();
  for (const note of notes) {
    const list = map.get(note.localDate) ?? [];
    list.push(note);
    map.set(note.localDate, list);
  }
  return Array.from(map.entries()).sort((a, b) => b[0].localeCompare(a[0]));
}
