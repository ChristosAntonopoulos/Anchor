import assert from 'node:assert/strict';
import test from 'node:test';
import {
  URGE_RESCUE_SECONDS,
  breathingPrompt,
  formatCountdown,
  localDateKey,
  normalizeUrgeSource,
} from './urgeRescue.ts';

test('countdown is 180 seconds and formats as m:ss', () => {
  assert.equal(URGE_RESCUE_SECONDS, 180);
  assert.equal(formatCountdown(180), '3:00');
  assert.equal(formatCountdown(9), '0:09');
  assert.equal(formatCountdown(-3), '0:00');
});

test('breathing prompt alternates every 4 seconds', () => {
  assert.equal(breathingPrompt(0), 'Breathe in slowly');
  assert.equal(breathingPrompt(3), 'Breathe in slowly');
  assert.equal(breathingPrompt(4), 'Breathe out slowly');
  assert.equal(breathingPrompt(8), 'Breathe in slowly');
});

test('local date key is YYYY-MM-DD', () => {
  assert.equal(localDateKey(new Date(2026, 11, 22)), '2026-12-22');
});

test('source param is constrained', () => {
  assert.equal(normalizeUrgeSource('lock'), 'lock');
  assert.equal(normalizeUrgeSource(['overlay']), 'overlay');
  assert.equal(normalizeUrgeSource('nope'), 'unknown');
});
