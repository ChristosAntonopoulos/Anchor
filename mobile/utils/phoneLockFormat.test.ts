import assert from 'node:assert/strict';
import { dayLabels, formatMinutes, parseHhMm } from './phoneLockFormat';

assert.equal(formatMinutes(0), '00:00');
assert.equal(formatMinutes(7 * 60 + 15), '07:15');
assert.equal(formatMinutes(19 * 60), '19:00');
assert.equal(parseHhMm('04:00', 0), 4 * 60);
assert.equal(parseHhMm('bad', 99), 99);
assert.equal(dayLabels([1, 2, 3, 4, 5, 6]), 'Mon, Tue, Wed, Thu, Fri, Sat');
assert.equal(dayLabels([]), 'Every day');

console.log('phoneLockFormat tests: ok');
