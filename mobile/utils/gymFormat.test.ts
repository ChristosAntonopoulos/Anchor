import assert from 'node:assert/strict';
import test from 'node:test';
import { filterGymVideos, formatGymDuration, uniqueGymCategories } from './gymFormat.ts';

test('formatGymDuration shows mm:ss and h:mm:ss', () => {
  assert.equal(formatGymDuration(0), '—');
  assert.equal(formatGymDuration(75), '1:15');
  assert.equal(formatGymDuration(35 * 60), '35:00');
  assert.equal(formatGymDuration(3661), '1:01:01');
});

test('uniqueGymCategories keeps first-seen order', () => {
  assert.deepEqual(
    uniqueGymCategories([{ category: 'Kettlebell' }, { category: 'mobility' }, { category: 'kettlebell' }]),
    ['kettlebell', 'mobility']
  );
});

test('filterGymVideos matches category and search text', () => {
  const videos = [
    { title: 'Swing flow', category: 'kettlebell', tags: ['morning'] },
    { title: 'Hip openers', category: 'mobility', tags: ['evening'] },
  ];
  assert.equal(filterGymVideos(videos, 'kettlebell', '').length, 1);
  assert.equal(filterGymVideos(videos, null, 'hip').length, 1);
  assert.equal(filterGymVideos(videos, null, 'morning').length, 1);
});
