import type { Debt } from './debts';
import type { Installment } from './payment-api';

export interface TrackedDebt {
  debt: Debt;
  paid: number;
  estimatedBalance: number | null;
  settledOn: string | null;
  next: Installment | null;
}

export interface Milestone {
  code: 'first-payment' | 'first-clear' | 'halfway' | 'debt-free';
  name: string;
  current: number;
  target: number;
  reached: boolean;
  earnedOn: string | null;
}

export interface Dashboard {
  garden: Garden;
  xp: { total: number; perSettlement: number; badgesEarned: number };
  path: RepaymentPath;
  asOf: string;
  total: number;
  cleared: number;
  progressPercent: number;
  totalPaid: number;
  paidThisMonth: number;
  estimatedOutstanding: number | null;
  unknownBalances: number;
  loans: TrackedDebt[];
  recent: {
    debtId: string;
    creditorName: string;
    date: string;
    amount: number;
    sequence: number;
  }[];
  milestones: Milestone[];
  nextMilestone: string | null;
}

export interface RepaymentPath {
  manual: boolean;
  order: string[];
  urgent: string[];
  review: string[];
}

export type Species =
  'lotus' | 'sunflower' | 'morning-glory' | 'hibiscus' | 'lavender' | 'dandelion';
export interface Flower {
  debtId: string;
  sequence: number | null;
  paidPercent: number | null;
  settled: boolean;
  creditorName: string;
  date: string;
  species: Species;
}
export interface Accessory {
  code: 'sunhat' | 'crown' | 'glasses' | 'shades' | 'bow' | 'scarf';
  slot: 'head' | 'eyes' | 'neck';
  price: number;
  name: string;
  owned: boolean;
  equipped: boolean;
}
export interface Garden {
  earned: number;
  spent: number;
  available: number;
  pending: number;
  perSettlement: number;
  items: Accessory[];
  flowers: Flower[];
}
export interface ShopChange {
  item: Accessory;
  action: 'wear' | 'remove' | 'buy';
}
