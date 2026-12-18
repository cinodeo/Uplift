import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';

export type Kind = 'payment' | 'fee' | 'increase' | 'decrease' | 'waiver' | 'undo' | 'settlement';
interface Entry {
  kind: Kind;
  amount: number | null;
  date: string;
  replaces: number | null;
  installmentDue: string | null;
}
export interface PaymentRequest extends Entry {
  requestId: string;
  confirmDuplicateOf?: number;
  revision: number;
}
export interface HistoryEntry extends Entry {
  sequence: number;
  active: boolean;
  recordedAt: string;
}
export interface Installment {
  due: string;
  remaining: number;
  overdue: boolean;
}
export interface PaymentSummary {
  settlementXp: number;
  settlementCoins: number;
  today: string;
  revision: number;
  paid: number;
  estimatedBalance: number;
  excess: number;
  settledOn: string | null;
  confirmedBalance: number | null;
  balanceAsOf: string | null;
  installments: Installment[];
  history: HistoryEntry[];
}

@Injectable({ providedIn: 'root' })
export class PaymentApi {
  private http = inject(HttpClient);
  get(id: string) {
    return this.http.get<PaymentSummary>(`/api/debts/${id}/payments`);
  }
  record(id: string, request: PaymentRequest) {
    return this.http.post<PaymentSummary>(`/api/debts/${id}/payments`, request);
  }
}
