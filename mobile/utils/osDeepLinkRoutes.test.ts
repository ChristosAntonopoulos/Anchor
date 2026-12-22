import assert from 'node:assert/strict';
import test from 'node:test';
import {
  OS_DEEP_LINK_HOME,
  isOsDeepLinkCandidate,
  osDeepLinkRouteKey,
  resolveOsDeepLinkTarget,
  rewriteSystemPath,
  targetForOsRoute,
} from './osDeepLinkRoutes';

test('pos://os/now (Personal AI) maps to home tabs — cold-start path forms', () => {
  for (const input of ['pos://os/now', '/os/now', 'os/now', '//os/now']) {
    assert.equal(osDeepLinkRouteKey(input), 'now', input);
    assert.equal(resolveOsDeepLinkTarget(input)?.path, OS_DEEP_LINK_HOME, input);
    assert.equal(rewriteSystemPath(input), OS_DEEP_LINK_HOME, input);
  }
});

test('known deep links resolve to real Expo routes', () => {
  assert.equal(resolveOsDeepLinkTarget('pos://os/morning')?.path, '/morning');
  assert.equal(resolveOsDeepLinkTarget('pos://os/night')?.path, '/night');
  assert.equal(resolveOsDeepLinkTarget('pos://os/motivation')?.path, '/motivation');
  assert.equal(resolveOsDeepLinkTarget('pos://os/gym')?.path, '/more/gym');
  assert.equal(resolveOsDeepLinkTarget('pos://os/urge-rescue')?.path, '/urge-rescue');
  assert.equal(rewriteSystemPath('pos://os/urge-rescue?source=lock'), '/urge-rescue?source=lock');
  assert.equal(resolveOsDeepLinkTarget('pos://os/tasks')?.path, '/(tabs)/tasks');
  assert.equal(resolveOsDeepLinkTarget('pos://os/block')?.path, '/(tabs)/schedule');
  assert.equal(resolveOsDeepLinkTarget('pos://os/meals')?.path, '/more/meals');
  assert.equal(resolveOsDeepLinkTarget('pos://os/capture')?.path, '/check-in/capture');
  assert.equal(resolveOsDeepLinkTarget('pos://os/pipeline')?.path, OS_DEEP_LINK_HOME);
});

test('unknown OS deep links fall back to home (no Unmatched Route)', () => {
  assert.equal(rewriteSystemPath('pos://os/does-not-exist'), OS_DEEP_LINK_HOME);
  assert.equal(rewriteSystemPath('/os/legacy-stale'), OS_DEEP_LINK_HOME);
  assert.equal(targetForOsRoute('weird').path, OS_DEEP_LINK_HOME);
});

test('non-OS paths pass through rewriteSystemPath unchanged', () => {
  assert.equal(rewriteSystemPath('/morning'), '/morning');
  assert.equal(rewriteSystemPath('/(tabs)/tasks'), '/(tabs)/tasks');
  assert.equal(rewriteSystemPath('/more/distraction-guard'), '/more/distraction-guard');
  assert.equal(isOsDeepLinkCandidate('/morning'), false);
  assert.equal(resolveOsDeepLinkTarget('/morning'), null);
});

test('cold-start proof: rewriteSystemPath never returns /os/now', () => {
  const rewritten = rewriteSystemPath('pos://os/now');
  assert.notEqual(rewritten, '/os/now');
  assert.notEqual(rewritten, 'os/now');
  assert.equal(rewritten, '/(tabs)');
});
