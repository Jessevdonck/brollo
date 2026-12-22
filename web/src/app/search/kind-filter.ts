import { Component, input, output } from '@angular/core';
import { MediaKind } from '../library/library.models';

@Component({
  selector: 'app-kind-filter',
  templateUrl: './kind-filter.html',
  styleUrl: './kind-filter.css',
})
export class KindFilter {
  readonly kind = input<MediaKind | null>(null);
  readonly changed = output<MediaKind | null>();

  protected readonly choices: { label: string; kind: MediaKind | null }[] = [
    { label: 'All', kind: null },
    { label: 'Photos', kind: 'Photo' },
    { label: 'Videos', kind: 'Video' },
  ];
}
