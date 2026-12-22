import {
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  inject,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { GridSize } from './grid-size';

const LOOK_TIME = 620;

// Visits every tile once before it starts over, because the number of tiles is not a multiple of this step.
const STEP = 5;

// A viewfinder that looks at one empty photo after another.
@Component({
  selector: 'app-search-animation',
  templateUrl: './search-animation.html',
  styleUrls: ['./photo-rows.css', './search-animation.css'],
})
export class SearchAnimation {
  protected readonly size = inject(GridSize);
  protected readonly ratios = [
    1.5, 0.75, 1.33, 1.78, 0.67, 1.5, 1, 1.33, 0.75, 1.5, 1.78, 1.33, 0.67, 1.5, 0.75, 1.33, 1.5, 1,
    1.78, 0.75, 1.5, 1.33,
  ];
  protected readonly current = signal(0);

  private readonly tiles = viewChildren<ElementRef<HTMLElement>>('tile');
  private readonly finder = viewChild.required<ElementRef<HTMLElement>>('finder');

  constructor() {
    afterRenderEffect(() => {
      const tile = this.tiles()[this.current()].nativeElement;
      const { style } = this.finder().nativeElement;
      style.translate = `${tile.offsetLeft}px ${tile.offsetTop}px`;
      style.width = `${tile.offsetWidth}px`;
      style.height = `${tile.offsetHeight}px`;
    });

    const timer = setInterval(
      () => this.current.update((current) => (current + STEP) % this.ratios.length),
      LOOK_TIME,
    );
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}
