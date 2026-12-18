import { Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import type { Dashboard } from './dashboard';

@Component({
  selector: 'app-garden-awards',
  imports: [DatePipe],
  templateUrl: './garden-awards.html',
  styleUrl: './garden-awards.scss',
})
export class GardenAwards {
  readonly data = input.required<Dashboard>();
  readonly fullBloom = computed(() =>
    this.data().milestones.some((badge) => badge.code === 'debt-free' && badge.reached),
  );
}
