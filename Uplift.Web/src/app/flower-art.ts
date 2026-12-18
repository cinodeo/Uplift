import { Component, input } from '@angular/core';
import type { Flower } from './dashboard';

@Component({
  selector: 'app-flower-art',
  templateUrl: './flower-art.html',
  styleUrl: './flower-art.scss',
  host: {
    '[class.bloomed]': 'data().settled',
    '[style.--paid]': "(data().paidPercent ?? 0) + '%'",
  },
})
export class FlowerArt {
  readonly data = input.required<Flower>();
}
