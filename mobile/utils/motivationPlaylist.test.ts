import assert from 'node:assert/strict';
import test from 'node:test';
import type { MotivationClip } from '../types/motivation.ts';
import { pickPlaylist } from './motivationPlaylist.ts';
import { reduceMorning, emptyWaiting } from './morningMode.ts';
import { reduceNight, emptyWaiting as emptyNight } from './nightMode.ts';

const clips: MotivationClip[] = [
  {
    id: 'a',
    title: 'A',
    sourceUrl: '',
    fileName: 'a.mp4',
    durationSec: 3,
    order: 2,
    enabled: true,
    createdAt: '2026-01-01T00:00:00Z',
  },
  {
    id: 'b',
    title: 'B',
    sourceUrl: '',
    fileName: 'b.mp4',
    durationSec: 3,
    order: 1,
    enabled: true,
    createdAt: '2026-01-01T00:00:00Z',
  },
  {
    id: 'c',
    title: 'C',
    sourceUrl: '',
    fileName: 'c.mp4',
    durationSec: 3,
    order: 3,
    enabled: false,
    createdAt: '2026-01-01T00:00:00Z',
  },
];

test('pickPlaylist orders enabled clips and respects count', () => {
  const list = pickPlaylist(clips, { count: 1 });
  assert.equal(list.length, 1);
  assert.equal(list[0].id, 'b');
});

test('pickPlaylist shuffle returns only enabled clips', () => {
  const list = pickPlaylist(clips, { shuffle: true });
  assert.equal(list.length, 2);
  assert.ok(list.every((c) => c.enabled !== false));
});

test('morning testBegin starts full ACTIVE routine with testRun', () => {
  const now = new Date('2026-06-15T10:00:00Z');
  const session = reduceMorning(emptyWaiting(now), { type: 'testBegin' }, now);
  assert.equal(session.testRun, true);
  assert.equal(session.status, 'ACTIVE');
  assert.equal(session.shorter, false);
});

test('night testBegin starts ACTIVE with testRun', () => {
  const now = new Date('2026-06-15T10:00:00Z');
  const session = reduceNight(emptyNight(now), { type: 'testBegin' }, now);
  assert.equal(session.testRun, true);
  assert.equal(session.status, 'ACTIVE');
});
