import { toSignal } from '@angular/core/rxjs-interop';
import { interval, map } from 'rxjs';
import { GardenSky } from './garden-sky';
import { FlowerReward } from './flower-reward';
import { FlowerBook } from './flower-book';
import { GardenAwards } from './garden-awards';
import {
  ChangeDetectorRef,
  inject,
  Component,
  ElementRef,
  viewChild,
  signal,
  computed,
  input,
  output,
} from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Dashboard, Flower, TrackedDebt } from './dashboard';
import { Plant } from './plant';
import { Icon } from './icon';

const manilaHour = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Manila',
  hour: '2-digit',
  hourCycle: 'h23',
});

function isNight() {
  const hour = Number(manilaHour.format(new Date()));
  return hour < 6 || hour >= 18;
}

@Component({
  selector: 'app-overview',
  imports: [FlowerReward, GardenSky, FlowerBook, GardenAwards, Plant, Icon, CurrencyPipe, DatePipe],
  templateUrl: './overview.html',
  styleUrl: './overview.scss',
})
export class Overview {
  readonly night = toSignal(interval(60_000).pipe(map(isNight)), { initialValue: isNight() });
  private collection = viewChild.required<ElementRef<HTMLElement>>('collection');

  showCollection() {
    const heading = this.collection().nativeElement;
    heading.focus();
    heading.scrollIntoView({ block: 'start' });
  }

  readonly data = input.required<Dashboard>();
  private changes = inject(ChangeDetectorRef);

  dismissReplay() {
    this.selected.set(null);
    // Remove the closed native dialog before another click can reuse its view.
    this.changes.detectChanges();
  }

  readonly selected = signal<Flower | null>(null);
  readonly earned = computed(() => {
    const { loans, garden } = this.data();
    const cleared = new Set(loans.filter((loan) => loan.settledOn).map((loan) => loan.debt.id));
    return new Map(
      garden.flowers.filter((f) => f.settled && cleared.has(f.debtId)).map((f) => [f.debtId, f]),
    );
  });
  readonly featured = computed(() => {
    const loans = this.data().loans;
    const blooms = this.earned();
    // The dashboard supplies collected flowers in descending settlement date order.
    const byId = new Map(loans.map((loan) => [loan.debt.id, loan]));
    const recent = Array.from(blooms.keys(), (id) => byId.get(id)!);
    return [...recent, ...loans.filter((loan) => !blooms.has(loan.debt.id))].slice(0, 4);
  });
  readonly milestones = input(false);
  readonly navigate = output<'milestone' | 'tracker' | 'form'>();
  readonly tick = output<TrackedDebt>();
  readonly upcoming = computed(() =>
    this.data()
      .loans.filter((l) => l.next)
      .sort((a, b) => a.next!.due.localeCompare(b.next!.due))
      .slice(0, 3),
  );
}
