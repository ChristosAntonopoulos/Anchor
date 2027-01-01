import assert from 'node:assert/strict';
import test from 'node:test';
import type { WalletSpend } from '../types';
import {
  groupUncategorisedByMerchant,
  merchantsMatch,
  normalizeMerchant,
  uncategorisedMerchantCount,
} from './merchantNormalizer.ts';

function spend(partial: Partial<WalletSpend> & Pick<WalletSpend, 'id' | 'merchant' | 'amount'>): WalletSpend {
  return {
    date: '2026-12-01',
    currency: 'EUR',
    sourceNotificationId: partial.id,
    packageName: 'wallet',
    ...partial,
  };
}

test('normalises trim, case, and trailing store numbers like the API', () => {
  assert.equal(normalizeMerchant('  Coffee Island  '), 'coffee island');
  assert.equal(normalizeMerchant('SKLAVENITIS 1234'), 'sklavenitis');
  assert.equal(normalizeMerchant('Sklavenitis #99'), 'sklavenitis');
  assert.equal(normalizeMerchant('AB Vassilopoulos-12'), 'ab vassilopoulos');
  assert.equal(normalizeMerchant('Cafe 12 Store 4'), 'cafe 12 store');
  assert.equal(normalizeMerchant(''), '');
});

test('matches repeats after normalise', () => {
  assert.equal(merchantsMatch('Sklavenitis 441', 'sklavenitis'), true);
  assert.equal(merchantsMatch('Sklavenitis', 'Coffee Island'), false);
  assert.equal(merchantsMatch('', 'coffee'), false);
});

test('groups repeating merchants once with count and total', () => {
  const groups = groupUncategorisedByMerchant([
    spend({ id: '1', merchant: 'Sklavenitis 12', amount: 10, date: '2026-12-02' }),
    spend({ id: '2', merchant: 'Coffee Island', amount: 3.5, date: '2026-12-03' }),
    spend({ id: '3', merchant: 'sklavenitis #4', amount: 7.5, date: '2026-12-01' }),
  ]);

  assert.equal(groups.length, 2);
  assert.equal(groups[0].merchant, 'Coffee Island');
  assert.equal(groups[0].count, 1);
  assert.equal(groups[0].total, 3.5);
  assert.equal(groups[1].key, 'sklavenitis');
  assert.equal(groups[1].count, 2);
  assert.equal(groups[1].total, 17.5);
  assert.equal(groups[1].spendId, '1');
  assert.equal(uncategorisedMerchantCount(groups[1].spends.concat(groups[0].spends)), 2);
});
