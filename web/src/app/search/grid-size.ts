import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'row-height';

export const MIN_ROW_HEIGHT = 90;
export const MAX_ROW_HEIGHT = 320;
const DEFAULT_ROW_HEIGHT = 130;

// How high the rows of photos are, in pixels.
@Injectable({ providedIn: 'root' })
export class GridSize {
  private readonly height = signal(Number(localStorage.getItem(STORAGE_KEY)) || DEFAULT_ROW_HEIGHT);

  readonly rowHeight = this.height.asReadonly();

  change(rowHeight: number): void {
    this.height.set(rowHeight);
    localStorage.setItem(STORAGE_KEY, String(rowHeight));
  }
}
