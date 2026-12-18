import {
  AfterViewInit,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  OnInit,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import type { Flower } from './dashboard';
import { Debts } from './debts';
import { FlowerArt } from './flower-art';
import { flowerNotes } from './flower-notes';

@Component({
  selector: 'app-flower-reward',
  imports: [FlowerArt],
  templateUrl: './flower-reward.html',
  styleUrl: './flower-reward.scss',
})
export class FlowerReward implements OnInit, AfterViewInit {
  // A new settlement needs a fresh dashboard. Replay uses the collected flower directly.
  readonly source = input.required<string | Flower>();
  readonly replay = computed(() => typeof this.source() !== 'string');
  readonly dismissed = output<void>();
  readonly collection = output<void>();
  readonly flower = signal<Flower | null | undefined>(undefined);
  readonly notes = flowerNotes;
  private dialog = viewChild.required<ElementRef<HTMLDialogElement>>('reward');
  private api = inject(Debts);
  private destroy = inject(DestroyRef);

  ngOnInit() {
    const source = this.source();
    if (typeof source !== 'string') {
      this.flower.set(source);
      return;
    }
    this.api
      .dashboard()
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (view) =>
          this.flower.set(
            view.garden.flowers.find((f) => f.debtId === source && f.settled) ?? null,
          ),
        error: () => this.flower.set(null),
      });
  }

  dismiss() {
    // Clear the selection immediately so a fast second activation restarts the bloom.
    this.dialog().nativeElement.close();
    this.dismissed.emit();
  }

  ngAfterViewInit() {
    this.dialog().nativeElement.showModal();
  }
}
