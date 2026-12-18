import { FlowerArt } from './flower-art';
import { flowerNotes } from './flower-notes';
import { Component, computed, input, output } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import type { Flower } from './dashboard';

@Component({
  selector: 'app-flower-book',
  imports: [DatePipe, FlowerArt, NgTemplateOutlet],
  templateUrl: './flower-book.html',
  styleUrl: './flower-book.scss',
})
export class FlowerBook {
  readonly replay = output<Flower>();
  readonly flowers = input.required<Flower[]>();
  readonly collected = computed(() => this.flowers().filter((flower) => flower.settled).length);
  readonly notes = flowerNotes;
}
