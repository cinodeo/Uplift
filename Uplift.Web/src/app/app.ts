import { GardenShop } from './garden-shop';
import { Mascot } from './mascot';
import { UpliftPath } from './uplift-path';
import { Icon } from './icon';
import { Overview } from './overview';
import { Dashboard, TrackedDebt, ShopChange } from './dashboard';
import { Installment } from './payment-api';
import { Payments } from './payments';
import { Component, viewChild, computed, DestroyRef, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { Debt, Debts } from './debts';

@Component({
  imports: [
    GardenShop,
    Mascot,
    UpliftPath,
    DatePipe,
    Icon,
    Overview,
    Payments,
    CurrencyPipe,
    ReactiveFormsModule,
  ],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  readonly paymentView = viewChild(Payments);
  private api = inject(Debts);
  private destroy = inject(DestroyRef);
  private fb = inject(FormBuilder);
  readonly dashboard = signal<Dashboard | null>(null);
  readonly page = signal<'home' | 'tracker' | 'milestone' | 'path' | 'shop'>('home');
  readonly fullFor = signal<string | null>(null);
  readonly paymentChoice = signal<'partial' | 'payoff' | null>(null);
  readonly tick = signal<Installment | null>(null);
  readonly tabs = [
    { name: 'Home', id: 'home', icon: 'home' },
    { name: 'Add Debt', id: 'form', icon: 'add' },
    { name: 'Milestone', id: 'milestone', icon: 'award' },
    { name: 'Tracker', id: 'tracker', icon: 'tracker' },
  ] as const;
  readonly active = computed(() =>
    this.mode() === 'form' && !this.selected()
      ? 'form'
      : this.mode() || this.page() === 'path'
        ? 'tracker'
        : this.page(),
  );
  readonly groups = computed(() => {
    const groups = new Map<string, TrackedDebt[]>();
    for (const loan of this.dashboard()?.loans ?? []) {
      const group = groups.get(loan.debt.creditorName);
      if (group) group.push(loan);
      else groups.set(loan.debt.creditorName, [loan]);
    }
    return Array.from(groups);
  });
  readonly loading = signal(false);
  readonly failed = signal(false);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly message = signal('');
  readonly mode = signal<'form' | 'rename' | 'delete' | 'payments' | null>(null);
  readonly selected = signal<Debt | undefined>(undefined);
  readonly form = this.fb.group({
    creditorName: this.fb.nonNullable.control('', [Validators.required, Validators.pattern(/\S/)]),
    principalAmount: this.fb.control<number | null>(null, Validators.required),
    monthlyPayment: this.fb.control<number | null>(null, Validators.required),
    interestRate: this.fb.control<number | null>(null, Validators.required),
    interestPeriod: this.fb.nonNullable.control<Debt['interestPeriod']>('unknown'),
    loanTermMonths: this.fb.control<number | null>(null, Validators.required),
    firstDueDate: this.fb.control<string | null>(null),
    confirmedBalance: this.fb.control<number | null>(null),
    balanceAsOf: this.fb.control<string | null>(null),
  });

  constructor() {
    this.load();
  }

  load() {
    this.error.set('');
    this.loading.set(true);
    this.failed.set(false);
    this.api
      .dashboard()
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (rows) => {
          this.dashboard.set(rows);
          this.loading.set(false);
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }

  navigate(tab: 'home' | 'milestone' | 'tracker' | 'form' | 'path' | 'shop') {
    if (tab === 'form' && this.active() === 'form') return;
    const refresh = this.mode() === 'payments';
    if (tab === 'form') this.open('form');
    else {
      this.open(null);
      this.page.set(tab);
    }
    if (refresh) this.load();
  }

  changeOutfit(change: ShopChange) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.api
      .shop(change)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.message.set(
            change.item.name +
              (change.action === 'remove'
                ? ' removed.'
                : change.action === 'buy'
                  ? ' added to your collection.'
                  : ' equipped.'),
          );
          this.load();
        },
        error: (response) => {
          this.busy.set(false);
          this.error.set(
            response.status === 409
              ? 'Your inventory or balance changed. Refresh the shop.'
              : 'Could not confirm the change. Refresh to check your inventory.',
          );
        },
      });
  }

  savePath(order: string[]) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.api
      .savePath(this.dashboard()!.path, order)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.message.set(order.length ? 'Order saved.' : 'Snowball restored.');
          this.load();
        },
        error: (response) => {
          this.busy.set(false);
          this.error.set(
            response.status === 409
              ? 'The order changed. Refresh the path before saving.'
              : 'Could not confirm your order. Refresh the path to check.',
          );
        },
      });
  }

  record(debt: Debt, choice: 'partial' | 'payoff') {
    this.open('payments', debt);
    this.paymentChoice.set(choice);
  }

  rename(debt: Debt) {
    const name = this.form.controls.creditorName.value.trim();
    if (!name || name.length > 200 || /\p{Cc}/u.test(name)) {
      this.error.set(
        'Enter a creditor or app name of 1–200 characters without control characters.',
      );
      return;
    }
    this.submit(this.api.rename(debt.id, name), 'Name updated.');
  }

  review(loan: TrackedDebt) {
    this.open('payments', loan.debt);
    this.tick.set(loan.next);
  }

  open(mode: 'form' | 'rename' | 'delete' | 'payments' | null, debt?: Debt) {
    this.error.set('');
    this.message.set('');
    this.fullFor.set(null);
    this.paymentChoice.set(null);
    this.tick.set(null);
    this.selected.set(debt);
    this.form.reset(debt);
    this.mode.set(mode);
    document.documentElement.scrollTop = 0;
  }

  save() {
    const value = this.form.getRawValue();
    const { principalAmount, monthlyPayment, interestRate, loanTermMonths } = value;
    if (
      this.form.invalid ||
      principalAmount === null ||
      monthlyPayment === null ||
      interestRate === null ||
      loanTermMonths === null
    ) {
      this.error.set('Check the required fields and enter a creditor name.');
      return;
    }
    if (!!value.balanceAsOf !== (value.confirmedBalance !== null)) {
      this.error.set('Enter both the confirmed balance and its date, or leave both blank.');
      return;
    }
    this.submit(
      this.api.save(
        {
          ...value,
          principalAmount,
          monthlyPayment,
          interestRate,
          loanTermMonths,
          firstDueDate: value.firstDueDate || null,
          balanceAsOf: value.balanceAsOf || null,
        },
        this.selected()?.id,
      ),
      'Debt saved.',
    );
  }

  remove(debt: Debt) {
    this.submit(this.api.remove(debt.id), 'Debt deleted.');
  }

  private submit(request: Observable<unknown>, success: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => {
        this.busy.set(false);
        this.open(null);
        this.page.set('tracker');
        this.message.set(success);
        this.load();
      },
      error: (response) => {
        this.busy.set(false);
        this.error.set(
          response.status === 400
            ? 'Check the amounts and dates. The balance date cannot be in the future.'
            : response.status === 409
              ? 'This debt has linked records or has changed. Refresh the list.'
              : 'Could not confirm the change. Refresh before trying again.',
        );
      },
    });
  }
}
