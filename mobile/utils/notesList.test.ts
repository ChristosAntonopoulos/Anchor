import assert from 'node:assert/strict';
import { groupNotesByDate, isNightNote } from './notesList.ts';
import type { Note } from '../types/notes.ts';

const sample: Note[] = [
  {
    id: '1',
    localDate: '2026-12-17',
    text: 'Night wind-down',
    source: 'nightly-ritual',
    tags: [],
    createdAt: '2026-12-17T21:00:00Z',
  },
  {
    id: '2',
    localDate: '2026-12-17',
    text: 'Voice capture',
    source: 'voice',
    tags: [],
    createdAt: '2026-12-17T10:00:00Z',
  },
  {
    id: '3',
    localDate: '2026-12-16',
    text: 'Manual',
    source: 'manual',
    linkedTaskId: 'task-1',
    tags: ['idea'],
    createdAt: '2026-12-16T12:00:00Z',
  },
];

assert.equal(isNightNote(sample[0]), true);
assert.equal(isNightNote(sample[1]), false);

const grouped = groupNotesByDate(sample);
assert.deepEqual(
  grouped.map(([d, notes]) => [d, notes.map((n) => n.id)]),
  [
    ['2026-12-17', ['1', '2']],
    ['2026-12-16', ['3']],
  ],
);

const nightOnly = sample.filter(isNightNote);
assert.equal(nightOnly.length, 1);
assert.equal(nightOnly[0].id, '1');

console.log('notesList.test.ts OK');
