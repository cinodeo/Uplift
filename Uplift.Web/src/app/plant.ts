import { Component, input, output } from '@angular/core';
import { FlowerArt } from './flower-art';
import { flowerNotes } from './flower-notes';
import type { Flower, TrackedDebt } from './dashboard';

@Component({
  selector: 'app-plant',
  templateUrl: './plant.html',
  imports: [FlowerArt],
  styleUrl: './plant.scss',
})
export class Plant {
  readonly loan = input<Pick<TrackedDebt, 'paid' | 'settledOn'>>();
  readonly flower = input<Flower>();
  readonly replay = output<Flower>();
  readonly notes = flowerNotes;
  readonly variant = input(0);
  readonly pots = ['#ec9366', '#79b5ad', '#f1b857', '#bd9cca', '#f29b99'];
  readonly petals = ['#ffbb36', '#f79791', '#fffcef', '#ebb3d7', '#ffad55'];
}
