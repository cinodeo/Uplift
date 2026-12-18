import { Component, input } from '@angular/core';

const paths = {
  home: 'M3 10 12 3l9 7v10q0 1-1 1h-5v-7H9v7H4q-1 0-1-1Z',
  add: 'M12 3a9 9 0 1 0 .01 0M12 8v8m-4-4h8',
  award: 'M7 3h10v6a5 5 0 0 1-10 0ZM7 5H3q0 6 5 6m9-6h4q0 6-5 6m-4 3v6m-4 1h8',
  tracker: 'M8 5H5a1 1 0 0 0-1 1v14q0 1 1 1h14q1 0 1-1V6q0-1-1-1h-3M8 3h8v4H8Zm0 11 3 3 5-6',
  leaf: 'M12 21v-5Q1 17 2 7q10-1 10 9 0-13 10-13 1 11-10 10',
  wallet: 'M20 9V6H5a2 2 0 0 1 0-4h12v4M3 4v14q0 2 2 2h15v-4m1-6h-5a3 3 0 0 0 0 6h5Z',
  coin: 'M12 2a10 10 0 1 0 .01 0M10 18V6h3a4 4 0 0 1 0 8h-3m-3-5h12m-12 2h12',
  calendar: 'M4 5h16q1 0 1 1v14H3V6q0-1 1-1M8 3v4m8-4v4M3 10h18m-13 5 3 2 5-4',
  check: 'M4 12l5 5L20 6',
  arrow: 'M4 12h16m-6-6 6 6-6 6',
  star: 'M12 2l3 6 7 1-5 5 1 7-6-3-6 3 1-7-5-5 7-1Z',
};
@Component({
  selector: 'app-icon',
  template: `<svg
    aria-hidden="true"
    width="22"
    height="22"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.9"
    stroke-linejoin="round"
    stroke-linecap="round"
  >
    <path [attr.d]="paths[name()]" />
  </svg>`,
  styles: ':host{display:inline-flex;vertical-align:middle}',
})
export class Icon {
  readonly name = input.required<keyof typeof paths>();
  readonly paths = paths;
}
