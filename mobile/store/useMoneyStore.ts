import { create } from 'zustand';
import type {
  CreateIncomeRequest,
  CreateManualExpenseRequest,
  EnvelopeMonth,
  MerchantRule,
  Notification,
  UpdateSpendRequest,
} from '../types';
import { apiClient } from '../services/api';
import { athensMonthString, parseWalletSpend } from '../utils/walletSpend';

interface MoneyStore {
  envelopes: EnvelopeMonth | null;
  rules: MerchantRule[];
  month: string;
  loading: boolean;
  error: string | null;

  fetchMoneySummary: () => Promise<void>;
  fetchRules: () => Promise<void>;
  createIncome: (request: CreateIncomeRequest) => Promise<void>;
  ingestWalletNotifications: (notifications?: Notification[]) => Promise<void>;
  categoriseSpend: (id: string, categoryId: string, applyToMerchant: boolean) => Promise<void>;
  updateSpend: (id: string, request: UpdateSpendRequest) => Promise<void>;
  deleteSpend: (id: string) => Promise<void>;
  createManualExpense: (request: CreateManualExpenseRequest) => Promise<void>;
  assignEnvelope: (categoryId: string, amount: number) => Promise<void>;
  moveEnvelope: (fromCategoryId: string, toCategoryId: string, amount: number) => Promise<void>;
  updateRule: (id: string, request: { pattern?: string; categoryId?: string }) => Promise<void>;
  deleteRule: (id: string) => Promise<void>;
  reset: () => void;
}

export const useMoneyStore = create<MoneyStore>((set, get) => ({
  envelopes: null,
  rules: [],
  month: athensMonthString(),
  loading: false,
  error: null,

  fetchMoneySummary: async () => {
    set({ loading: true, error: null });
    try {
      const month = get().month || athensMonthString();
      const envelopes = await apiClient.getMoneyEnvelopes(month);
      set({ envelopes, month: envelopes.month, loading: false });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to load money',
        loading: false,
      });
    }
  },

  fetchRules: async () => {
    try {
      const rules = await apiClient.getMerchantRules();
      set({ rules });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to load merchant rules',
      });
    }
  },

  createIncome: async (request: CreateIncomeRequest) => {
    try {
      await apiClient.createIncome(request);
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to create income entry',
      });
    }
  },

  ingestWalletNotifications: async (notifications) => {
    try {
      const inbox =
        notifications ??
        (await apiClient.getNotifications({ limit: 100 })).notifications;
      const known = new Set(
        (get().envelopes?.spends ?? []).map((item) => item.sourceNotificationId)
      );
      let wrote = false;
      for (const notification of inbox) {
        const spend = parseWalletSpend(notification);
        if (!spend || known.has(spend.sourceNotificationId)) {
          continue;
        }
        await apiClient.createWalletSpend(spend);
        known.add(spend.sourceNotificationId);
        wrote = true;
      }
      if (wrote || !get().envelopes) {
        await get().fetchMoneySummary();
      }
    } catch (error) {
      console.warn('Could not ingest Google Wallet payments', error);
    }
  },

  categoriseSpend: async (id, categoryId, applyToMerchant) => {
    try {
      await apiClient.categoriseSpend(id, categoryId, applyToMerchant);
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to categorise spend',
      });
    }
  },

  updateSpend: async (id, request) => {
    try {
      await apiClient.updateSpend(id, request);
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to update spend',
      });
    }
  },

  deleteSpend: async (id) => {
    try {
      await apiClient.deleteSpend(id);
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to delete spend',
      });
    }
  },

  createManualExpense: async (request) => {
    try {
      await apiClient.createManualExpense(request);
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to add expense',
      });
    }
  },

  assignEnvelope: async (categoryId, amount) => {
    try {
      const envelopes = await apiClient.assignMoneyEnvelope(get().month, categoryId, amount);
      set({ envelopes });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to assign envelope',
      });
    }
  },

  moveEnvelope: async (fromCategoryId, toCategoryId, amount) => {
    try {
      const envelopes = await apiClient.moveMoneyEnvelope(
        get().month,
        fromCategoryId,
        toCategoryId,
        amount
      );
      set({ envelopes });
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to move money',
      });
    }
  },

  updateRule: async (id, request) => {
    try {
      await apiClient.updateMerchantRule(id, request);
      await get().fetchRules();
      await get().fetchMoneySummary();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to update rule',
      });
    }
  },

  deleteRule: async (id) => {
    try {
      await apiClient.deleteMerchantRule(id);
      await get().fetchRules();
    } catch (error) {
      set({
        error: error instanceof Error ? error.message : 'Failed to delete rule',
      });
    }
  },

  reset: () => {
    set({ envelopes: null, rules: [], loading: false, error: null, month: athensMonthString() });
  },
}));

export function orderedCategoryIds(envelopes: EnvelopeMonth | null): string[] {
  if (!envelopes) {
    return [];
  }
  const seen = new Set<string>();
  const ordered: string[] = [];
  for (const id of [...envelopes.recentCategoryIds, ...envelopes.mostUsedCategoryIds]) {
    if (!seen.has(id)) {
      seen.add(id);
      ordered.push(id);
    }
  }
  for (const category of envelopes.categories) {
    if (!seen.has(category.id)) {
      seen.add(category.id);
      ordered.push(category.id);
    }
  }
  return ordered;
}
