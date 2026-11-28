import assert from 'node:assert/strict';
import test from 'node:test';
import {
  COPY,
  MORNING_TOTAL_SECONDS,
  STEP_ORDER,
  STEP_SECONDS,
  currentCommand,
  emptyWaiting,
  fallbackFirstTask,
  formatClock,
  isAtOrAfterTrigger,
  localDateKey,
  normalizeMorningSession,
  progressMeta,
  reduceMorning,
  shouldSpeak,
  stepRemainingSeconds,
  timeBudgetOk,
} from './morningMode.ts';

const morning = (h: number, m = 0, s = 0) => new Date(2026, 10, 12, h, m, s, 0);

function unlockReady(now = morning(7, 15)) {
  return reduceMorning(emptyWaiting(now), { type: 'unlock', fromUserPresent: true }, now);
}

function startShort(now = morning(7, 15)) {
  return reduceMorning(unlockReady(now), { type: 'begin', shorter: true }, now);
}

function startFull(now = morning(7, 15)) {
  return reduceMorning(unlockReady(now), { type: 'begin', shorter: false }, now);
}

test('planned durations total catalog morning minutes', () => {
  assert.equal(
    STEP_ORDER.reduce((sum, id) => sum + STEP_SECONDS[id], 0),
    MORNING_TOTAL_SECONDS
  );
  assert.equal(timeBudgetOk(), true);
  assert.equal(STEP_SECONDS.settle, 300);
});

test('unlock before 07:15 does not offer start', () => {
  const now = morning(7, 14);
  const waiting = emptyWaiting(now);
  const next = reduceMorning(waiting, { type: 'unlock', fromUserPresent: true }, now);
  assert.equal(next.status, 'NOT_DUE');
  assert.equal(isAtOrAfterTrigger(now), false);
});

test('first unlock at 07:15 opens READY start card, not ACTIVE', () => {
  const now = morning(7, 15);
  const session = unlockReady(now);
  assert.equal(session.status, 'READY');
  assert.equal(session.currentStep, 'water');
  const again = reduceMorning(session, { type: 'unlock', fromUserPresent: true }, morning(7, 35));
  assert.equal(again.status, 'READY');
  assert.equal(again.id, session.id);
});

test('Start begins shorter path; Full routine uses all five steps', () => {
  const short = startShort();
  assert.equal(short.status, 'ACTIVE');
  assert.equal(short.shorter, true);
  assert.equal(short.currentStep, 'water');
  assert.match(currentCommand(short), /glass of water/i);

  const full = startFull();
  assert.equal(full.status, 'ACTIVE');
  assert.equal(full.shorter, false);
  assert.equal(progressMeta(full).total, 5);
  assert.equal(progressMeta(short).total, 2);
});

test('unlock that is not USER_PRESENT is ignored', () => {
  const now = morning(7, 30);
  const next = reduceMorning(emptyWaiting(now), { type: 'unlock', fromUserPresent: false }, now);
  assert.equal(next.status, 'WAITING_FOR_FIRST_UNLOCK');
});

test('late first unlock still offers start', () => {
  const session = unlockReady(morning(7, 35));
  assert.equal(session.status, 'READY');
  assert.equal(localDateKey(morning(7, 35)), '2026-11-12');
});

test('completed routine does not activate again the same day', () => {
  let session = startShort(morning(7, 15));
  session = reduceMorning(session, { type: 'endEarly' }, morning(7, 16));
  session = reduceMorning(session, { type: 'confirmEnd' }, morning(7, 16));
  assert.equal(session.status, 'ENDED_EARLY');
  const again = reduceMorning(session, { type: 'unlock', fromUserPresent: true }, morning(8));
  assert.equal(again.status, 'ENDED_EARLY');
});

test('new local date resets after completion', () => {
  let session = startShort(morning(7, 15));
  session = reduceMorning(session, { type: 'confirmEnd' }, morning(7, 15));
  session = reduceMorning({ ...session, status: 'COMPLETED', localDate: '2026-11-12' }, { type: 'civilRollover' }, new Date(2026, 10, 13, 8, 0, 0));
  assert.equal(session.localDate, '2026-11-13');
  assert.equal(session.status, 'WAITING_FOR_FIRST_UNLOCK');
});

test('full path water ready then move uses routine command as one block', () => {
  let session = startFull(morning(7, 15));
  session = reduceMorning(session, { type: 'ready' }, morning(7, 15, 20));
  assert.equal(session.currentStep, 'move');
  assert.match(currentCommand(session), /outside|phone stays/i);
  session = reduceMorning(session, { type: 'easier' }, morning(7, 15, 21));
  assert.match(session.helpText ?? '', /door|air|feet|seated|sit/i);
});

test('brush is a single timed block from data (no invented substeps)', () => {
  let session = startFull(morning(7, 15));
  session = { ...session, currentStep: 'brush', currentSubstep: 0, brush: [] };
  assert.equal(session.brush.length, 0);
  session = reduceMorning(session, { type: 'skip' }, morning(7, 20));
  assert.equal(session.currentStep, 'settle');
});

test('settle stays silent after the opening line and keeps remaining time across pause', () => {
  let session = startFull(morning(7, 15));
  session = { ...session, currentStep: 'settle', status: 'ACTIVE', stepElapsedAtAnchor: 0, stepAnchorMs: morning(8).getTime(), sessionAnchorMs: morning(8).getTime() };
  const spoken = shouldSpeak(session, { ...session, currentStep: 'brush' });
  assert.match(spoken ?? '', /sit|breath/i);
  const later = reduceMorning(session, { type: 'tick' }, morning(8, 2));
  assert.equal(shouldSpeak(later, session), null);
  const paused = reduceMorning(later, { type: 'pause' }, morning(8, 2));
  assert.equal(paused.status, 'PAUSED');
  assert.equal(paused.stepElapsedSeconds, 120);
  const resumed = reduceMorning(paused, { type: 'resume' }, morning(8, 4));
  const after = reduceMorning(resumed, { type: 'tick' }, morning(8, 4, 10));
  assert.ok(after.stepElapsedSeconds >= 129 && after.stepElapsedSeconds <= 131);
});

test('stopping settle early records actual duration and is not punished', () => {
  let session = startFull(morning(7, 15));
  session = {
    ...session,
    currentStep: 'settle',
    status: 'ACTIVE',
    stepElapsedAtAnchor: 90,
    stepAnchorMs: morning(8).getTime(),
    sessionAnchorMs: morning(8).getTime(),
  };
  session = reduceMorning(session, { type: 'skip' }, morning(8, 0, 10));
  assert.equal(session.status, 'PAUSED');
  assert.equal(session.settleActualSeconds, 100);
  assert.ok(session.skippedSteps.includes('settle'));
  assert.equal(session.helpText, COPY.settleStopped);
});

test('short path after water offers win; Done completes morning (not ENDED_EARLY)', () => {
  let session = startShort(morning(7, 15));
  session = reduceMorning(session, { type: 'ready' }, morning(7, 15, 10));
  assert.equal(session.winOffer, true);
  assert.equal(session.status, 'PAUSED');
  assert.ok(session.completedSteps.includes('water'));

  const done = reduceMorning(session, { type: 'finishAfterWin' }, morning(7, 16));
  assert.equal(done.status, 'COMPLETED');
  assert.equal(done.endedReason, 'short_path_done');
  assert.notEqual(done.status, 'ENDED_EARLY');
});

test('short path Continue after water goes to task', () => {
  let session = startShort(morning(7, 15));
  session = reduceMorning(session, { type: 'ready' }, morning(7, 15, 10));
  session = reduceMorning(session, { type: 'continueAfterWin' }, morning(7, 16));
  assert.equal(session.winOffer, false);
  assert.equal(session.status, 'ACTIVE');
  assert.equal(session.currentStep, 'task');
});

test('first task uses progressive physical actions, not a list', () => {
  let session = startFull(morning(7, 15));
  session = reduceMorning(session, { type: 'setFirstTask', task: fallbackFirstTask({ id: 't1', title: 'Write the morning engine' }) }, morning(7, 15));
  session = { ...session, currentStep: 'task', status: 'ACTIVE' };
  assert.equal(currentCommand(session), COPY.fallbackFirstAction);
  session = reduceMorning(session, { type: 'ready' }, morning(7, 28));
  assert.equal(currentCommand(session), COPY.fallbackNext);
  session = reduceMorning(session, { type: 'ready' }, morning(7, 29));
  assert.equal(currentCommand(session), COPY.fallbackChoose);
});

test('clock formatting is zero-padded', () => {
  assert.equal(formatClock(300), '05:00');
  assert.equal(formatClock(5), '00:05');
});

test('missing brush array does not crash planned/remaining timers', () => {
  const now = morning(7, 20);
  const raw = {
    ...emptyWaiting(now),
    status: 'ACTIVE' as const,
    currentStep: 'brush' as const,
    currentSubstep: 0,
    brush: undefined as unknown as [],
  };
  const remaining = stepRemainingSeconds(raw as never);
  assert.ok(remaining > 0);
  const normalized = normalizeMorningSession(raw as never, now);
  assert.equal(normalized.brush.length, 0);
  const advanced = reduceMorning(raw as never, { type: 'ready' }, now);
  assert.equal(advanced.currentStep, 'settle');
});

test('currentSubstep past end is clamped when brush substeps exist', () => {
  const now = morning(7, 20);
  let session = startFull(now);
  session = {
    ...session,
    currentStep: 'brush',
    currentSubstep: 99,
    brush: [
      { id: 'teeth', seconds: 60, command: 'Brush' },
      { id: 'wash', seconds: 60, command: 'Wash' },
    ],
  };
  const remaining = stepRemainingSeconds(session);
  assert.ok(remaining > 0);
  const next = reduceMorning(session, { type: 'tick' }, now);
  assert.ok(next.currentSubstep < next.brush.length);
});
