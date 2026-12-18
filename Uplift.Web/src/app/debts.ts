import type { Dashboard, RepaymentPath, ShopChange } from './dashboard';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';

export interface DebtInput {
  creditorName: string;
  principalAmount: number;
  interestRate: number;
  interestPeriod: 'unknown' | 'annual' | 'monthly';
  monthlyPayment: number;
  loanTermMonths: number;
  firstDueDate: string | null;
  confirmedBalance: number | null;
  balanceAsOf: string | null;
}

export interface Debt extends DebtInput {
  id: string;
  totalPayable: number;
  legacyDueDate: string | null;
}

@Injectable({ providedIn: 'root' })
export class Debts {
  private http = inject(HttpClient);
  private url = '/api/debts';

  dashboard() {
    return this.http.get<Dashboard>('/api/dashboard');
  }
  shop({ item, action }: ShopChange) {
    return this.http.put<void>('/api/garden/items/' + item.code, { action });
  }
  savePath(path: RepaymentPath, order: string[]) {
    return this.http.put<void>('/api/dashboard/path', {
      expectedManual: path.manual,
      expectedOrder: path.order,
      order,
    });
  }
  save(input: DebtInput, id?: string) {
    return id
      ? this.http.put<void>(this.url + '/' + id, input)
      : this.http.post<Debt>(this.url, input);
  }
  rename(id: string, creditorName: string) {
    return this.http.put<void>(this.url + '/' + id + '/creditor', { creditorName });
  }
  remove(id: string) {
    return this.http.delete<void>(this.url + '/' + id);
  }
}
