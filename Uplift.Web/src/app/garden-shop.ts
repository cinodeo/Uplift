import { Component, input, output, linkedSignal } from '@angular/core';
import type { Accessory, Garden, ShopChange } from './dashboard';
import { Mascot } from './mascot';

@Component({
  selector: 'app-garden-shop',
  imports: [Mascot],
  templateUrl: './garden-shop.html',
  styleUrl: './garden-shop.scss',
})
export class GardenShop {
  readonly garden = input.required<Garden>();
  readonly busy = input(false);
  readonly error = input('');
  readonly change = output<ShopChange>();
  readonly refresh = output<void>();
  readonly preview = linkedSignal<Garden, Accessory | undefined>({
    source: this.garden,
    computation: () => undefined,
  });
}
