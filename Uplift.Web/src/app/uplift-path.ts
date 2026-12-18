import {
  Component,
  computed,
  input,
  output,
  signal,
  OnChanges,
  SimpleChanges,
} from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Dashboard, TrackedDebt } from './dashboard';
import { Plant } from './plant';
import { Icon } from './icon';

@Component({
  selector: 'app-uplift-path',
  imports: [CurrencyPipe, DatePipe, Plant, Icon],
  templateUrl: './uplift-path.html',
  styleUrl: './uplift-path.scss',
})
export class UpliftPath implements OnChanges {
  readonly data = input.required<Dashboard>();
  readonly busy = input(false);
  readonly error = input('');
  readonly save = output<string[]>();
  readonly refresh = output<void>();
  readonly payments = output<TrackedDebt>();
  readonly tracker = output<void>();
  readonly draft = signal<string[] | null>(null);
  readonly order = computed(() => this.draft() ?? this.data().path.order);
  readonly rows = computed(
    () => new Map(this.data().loans.map((loan, index) => [loan.debt.id, { loan, index }])),
  );
  readonly announcement = signal('');

  ngOnChanges(changes: SimpleChanges) {
    if (changes['data']) this.cancel();
  }

  move(index: number, delta: -1 | 1) {
    const ids = [...this.order()];
    const to = index + delta;
    if (this.busy() || to < 0 || to >= ids.length) return;
    [ids[index], ids[to]] = [ids[to], ids[index]];
    this.draft.set(ids);
    this.announcement.set(
      `${this.rows().get(ids[to])!.loan.debt.creditorName} moved to position ${to + 1}.`,
    );
  }

  cancel() {
    this.draft.set(null);
    this.announcement.set('');
  }
}
