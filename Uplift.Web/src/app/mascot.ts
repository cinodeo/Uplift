import { Component, computed, input } from '@angular/core';
import type { Accessory } from './dashboard';

@Component({
  selector: 'app-mascot',
  templateUrl: './mascot.html',
  styles: ':host{display:block}svg{display:block;width:100%}',
})
export class Mascot {
  readonly items = input.required<Accessory[]>();
  readonly preview = input<Accessory>();
  readonly outfit = computed(() => {
    const test = this.preview();
    const wearing = this.items()
      .filter((i) => i.equipped && i.slot !== test?.slot)
      .map((i) => i.code);
    if (test) wearing.push(test.code);
    return new Set(wearing);
  });
}
