import { Component } from '@angular/core';

@Component({
  selector: 'app-garden-sky',
  template: `
    <div class="land"></div>
    <div class="day">
      <i class="sun"></i>
      <i class="cloud"></i><i class="cloud far"></i>
    </div>
    <div class="dusk">
      <i class="moon"></i>
      @for (point of stars; track $index) {
        <i
          class="star"
          [style.left.%]="point[0]"
          [style.top.%]="point[1]"
          [style.animation-delay.s]="-$index * 0.71"
        ></i>
      }
    </div>
  `,
  styleUrl: './garden-sky.scss',
})
export class GardenSky {
  readonly stars = [
    [5, 23],
    [10, 9],
    [16, 32],
    [22, 15],
    [29, 6],
    [32, 36],
    [40, 23],
    [46, 9],
    [51, 32],
    [57, 17],
    [62, 7],
    [65, 28],
    [71, 14],
    [76, 32],
    [79, 5],
    [89, 12],
    [94, 26],
    [98, 6],
  ];
}
