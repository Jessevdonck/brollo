import { Component, inject, input, output } from '@angular/core';
import { thumbnailUrl } from '../library/file-urls';
import { SearchResult } from '../library/library.models';
import { DurationPipe } from '../shared/duration-pipe';
import { GridSize } from './grid-size';

// Very wide or high photos are cut off a little, so they do not take a whole row or almost disappear.
const MIN_RATIO = 0.5;
const MAX_RATIO = 3;

@Component({
  selector: 'app-result-grid',
  imports: [DurationPipe],
  templateUrl: './result-grid.html',
  styleUrls: ['./photo-rows.css', './result-grid.css'],
})
export class ResultGrid {
  protected readonly size = inject(GridSize);

  readonly results = input.required<SearchResult[]>();
  readonly opened = output<number>();

  protected thumbnail(result: SearchResult): string {
    return thumbnailUrl(result.fileId, result.moments[0]?.timestamp);
  }

  protected fit(item: HTMLElement, { naturalWidth, naturalHeight }: HTMLImageElement): void {
    const ratio = Math.min(Math.max(naturalWidth / naturalHeight, MIN_RATIO), MAX_RATIO);
    item.style.setProperty('--ratio', String(ratio));
  }
}
