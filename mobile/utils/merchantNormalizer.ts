import type { WalletSpend } from '../types';

const TRAILING_STORE_NUMBER = /[\s#.\-]*\d+\s*$/;

/**
 * Matches backend MerchantNormalizer: trim, case, strip trailing store numbers.
 */
export function normalizeMerchant(merchant?: string | null): string {
  if (!merchant || !merchant.trim()) {
    return '';
  }

  let value = merchant.trim().replace(/\s+/g, ' ').toLowerCase();
  let previous = '';
  while (value !== previous && value.length > 0) {
    previous = value;
    value = value.replace(TRAILING_STORE_NUMBER, '').trim();
  }
  return value;
}

export function merchantsMatch(left?: string | null, right?: string | null): boolean {
  const normalisedLeft = normalizeMerchant(left);
  const normalisedRight = normalizeMerchant(right);
  return normalisedLeft.length > 0 && normalisedRight.length > 0 && normalisedLeft === normalisedRight;
}

export interface MerchantInboxGroup {
  key: string;
  merchant: string;
  count: number;
  total: number;
  currency: string;
  latestDate: string;
  spendId: string;
  spends: WalletSpend[];
}

function displayMerchant(spends: WalletSpend[]): string {
  const names = spends.map((spend) => spend.merchant.trim()).filter(Boolean);
  if (names.length === 0) {
    return 'Unknown shop';
  }
  return names.reduce((best, name) => {
    const bestNorm = normalizeMerchant(best);
    const nameNorm = normalizeMerchant(name);
    if (nameNorm.length > 0 && nameNorm.length < bestNorm.length) {
      return name;
    }
    return best;
  });
}

/** Group uncategorised spends so each normalised merchant appears once. */
export function groupUncategorisedByMerchant(spends: WalletSpend[]): MerchantInboxGroup[] {
  const groups = new Map<string, WalletSpend[]>();
  for (const spend of spends) {
    const key = normalizeMerchant(spend.merchant) || spend.id;
    const existing = groups.get(key);
    if (existing) {
      existing.push(spend);
    } else {
      groups.set(key, [spend]);
    }
  }

  return [...groups.entries()]
    .map(([key, items]) => {
      const ordered = [...items].sort((a, b) => {
        if (a.date === b.date) {
          return 0;
        }
        return a.date < b.date ? 1 : -1;
      });
      const latest = ordered[0];
      return {
        key,
        merchant: displayMerchant(ordered),
        count: ordered.length,
        total: ordered.reduce((sum, spend) => sum + spend.amount, 0),
        currency: latest.currency || 'EUR',
        latestDate: latest.date,
        spendId: latest.id,
        spends: ordered,
      };
    })
    .sort((a, b) => {
      if (a.latestDate === b.latestDate) {
        return a.merchant.localeCompare(b.merchant);
      }
      return a.latestDate < b.latestDate ? 1 : -1;
    });
}

export function uncategorisedMerchantCount(spends: WalletSpend[] | undefined): number {
  return groupUncategorisedByMerchant(spends ?? []).length;
}
