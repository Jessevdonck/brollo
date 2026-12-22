import { Component, inject } from '@angular/core';
import { GridSize, MAX_ROW_HEIGHT, MIN_ROW_HEIGHT } from './grid-size';

@Component({
  selector: 'app-size-slider',
  template: `
    <input
      #slider
      type="range"
      aria-label="Size of the photos"
      title="Size of the photos"
      step="10"
      [min]="min"
      [max]="max"
      [value]="size.rowHeight()"
      (input)="size.change(slider.valueAsNumber)"
    />
  `,
  styleUrl: './size-slider.css',
})
export class SizeSlider {
  protected readonly size = inject(GridSize);
  protected readonly min = MIN_ROW_HEIGHT;
  protected readonly max = MAX_ROW_HEIGHT;
}
