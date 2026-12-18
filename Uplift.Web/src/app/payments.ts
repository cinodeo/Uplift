import { FlowerReward } from './flower-reward';
import { Plant } from './plant';
import { CurrencyPipe } from '@angular/common';
import {
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  OnInit,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Debt } from './debts';
import {
  HistoryEntry,
  Installment,
  Kind,
  PaymentApi,
  PaymentRequest,
  PaymentSummary,
} from './payment-api';

@Component({
  selector: 'app-payments',
  imports: [FlowerReward, Plant, ReactiveFormsModule, CurrencyPipe],
  templateUrl: './payments.html',
  styleUrls: ['./app.scss', './payments.scss'],
})
export class Payments implements OnInit {
  readonly debt = input.required<Debt>();
  readonly initialChoice = input<'partial' | 'payoff' | null>(null);
  readonly initialTick = input<Installment | null>(null);
  readonly backLabel = input('My debts');
  readonly flowers = output<void>();
  readonly back = output<void>();
  private api = inject(PaymentApi);
  private destroy = inject(DestroyRef);
  private fb = inject(FormBuilder);
  readonly data = signal<PaymentSummary | null>(null);
  readonly awaitingConfirmation = computed(() => {
    const ledger = this.data();
    return (
      !!ledger &&
      !ledger.settledOn &&
      ledger.estimatedBalance === 0 &&
      (ledger.confirmedBalance != null || this.debt().totalPayable > 0)
    );
  });
  readonly next = computed(() => this.data()?.installments.find((item) => item.remaining > 0));
  readonly history = computed(() => this.data()?.history.slice().reverse());
  readonly busy = signal(false);
  readonly error = signal('');
  readonly celebrating = signal(false);
  readonly message = signal('');
  readonly duplicate = signal<PaymentRequest | null>(null);
  readonly retry = signal<PaymentRequest | null>(null);
  readonly editing = signal<{
    kind: Kind;
    target?: HistoryEntry;
    tick?: Installment;
    choice?: 'partial' | 'payoff';
  } | null>(null);
  readonly labels: Record<Kind, string> = {
    payment: 'Payment',
    fee: 'Fee',
    waiver: 'Waiver',
    increase: 'Balance increase',
    decrease: 'Balance decrease',
    settlement: 'Settlement',
    undo: 'Undo',
  };
  readonly form = this.fb.group({
    date: this.fb.nonNullable.control('', Validators.required),
    amount: this.fb.control<number | null>(null, [Validators.min(0.01), Validators.max(999999999)]),
    kind: this.fb.nonNullable.control<Kind>('payment'),
  });

  ngOnInit() {
    this.load(this.initialTick(), this.initialChoice());
  }

  load(initial: Installment | null = null, choice: 'partial' | 'payoff' | null = null) {
    this.data.set(null);
    this.cancel();
    this.busy.set(true);
    this.api
      .get(this.debt().id)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.data.set(data);
          if ((choice || initial) && this.awaitingConfirmation()) {
            this.message.set(
              'The balance changed. Review history before recording another payment.',
            );
          } else if (choice && !data.settledOn) {
            this.start('payment', undefined, undefined, choice);
          } else if (initial) {
            const next = this.next();
            if (
              !data.settledOn &&
              next?.due === initial.due &&
              next.remaining === initial.remaining
            ) {
              this.start('payment', undefined, next);
            } else this.error.set('This installment changed. Review the latest history.');
          }
          this.busy.set(false);
        },
        error: () => {
          this.busy.set(false);
          this.data.set(null);
          this.error.set('Could not load payments.');
        },
      });
  }

  start(kind: Kind, target?: HistoryEntry, tick?: Installment, choice?: 'partial' | 'payoff') {
    this.cancel();
    this.editing.set({ kind, target, tick, choice });
    this.form.reset({
      kind,
      date: kind === 'undo' ? this.data()!.today : (target?.date ?? this.data()!.today),
      amount: kind === 'undo' ? null : (tick?.remaining ?? target?.amount ?? null),
    });
  }

  cancel() {
    this.celebrating.set(false);
    this.editing.set(null);
    this.duplicate.set(null);
    this.retry.set(null);
    this.message.set('');
    this.error.set('');
  }

  save() {
    const edit = this.editing();
    if (!edit || this.busy() || this.retry() || this.duplicate()) return;
    const value = this.form.getRawValue();
    const monetary = value.kind !== 'undo' && value.kind !== 'settlement';
    if (this.form.invalid || (monetary && value.amount === null)) {
      this.error.set('Check the amount and date.');
      return;
    }
    this.send({
      ...value,
      revision: this.data()!.revision,
      requestId: crypto.randomUUID(),
      replaces: edit.target?.sequence ?? null,
      installmentDue: edit.tick?.due ?? null,
    });
  }

  send(request: PaymentRequest) {
    if (this.busy()) return;
    this.busy.set(true);
    this.duplicate.set(null);
    this.error.set('');
    this.api
      .record(this.debt().id, request)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          const previous = this.data()!;
          const payoff = this.editing()?.choice === 'payoff';
          this.data.set(data);
          this.busy.set(false);
          this.cancel();
          document.documentElement.scrollTop = 0;
          if (request.kind === 'settlement' && data.settledOn && !previous.settledOn) {
            this.celebrating.set(true);
          } else if (previous.settlementXp && !data.settlementXp) {
            this.message.set('Settlement reversed. Your garden and XP have been updated.');
          } else if (payoff && !data.settledOn) {
            this.message.set(
              'Payment recorded. Confirm settlement separately once your creditor verifies the debt is cleared.',
            );
          } else if (request.installmentDue) {
            this.message.set('Installment saved. Your payment is in history.');
          } else if (!previous.paid && data.paid && !data.settledOn) {
            this.message.set(
              'History updated. Your first payment on this debt helped your plant grow!',
            );
          } else {
            this.message.set('History updated.');
          }
        },
        error: (response) => {
          document.documentElement.scrollTop = 0;
          this.busy.set(false);
          if (response.status === 409) {
            this.retry.set(null);
            const match = response.error?.duplicateSequence;
            if (request.kind === 'payment' && Number.isInteger(match) && match > 0) {
              this.duplicate.set({ ...request, confirmDuplicateOf: match });
            } else {
              this.error.set(response.error?.detail || 'History changed. Refresh and review.');
            }
          } else if (response.status === 400) {
            this.retry.set(null);
            this.error.set('Use a valid date and a positive amount with up to two decimal places.');
          } else {
            this.retry.set(request);
            this.error.set(
              'Could not confirm the save. Retry the same request or refresh history.',
            );
          }
        },
      });
  }
}
