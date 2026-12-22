import { httpResource } from '@angular/common/http';
import { Component, computed, input, output, signal } from '@angular/core';
import { FilterMenu } from './filter-menu';

interface PlaceCount {
  // Such as "Belgium" or "Ghent, Flanders, Belgium".
  label: string;
  fileCount: number;
}

// The browser gets slow with a longer list. The rest can still be typed.
const MAX_SUGGESTIONS = 500;

@Component({
  selector: 'app-place-filter',
  imports: [FilterMenu],
  templateUrl: './place-filter.html',
  styleUrl: './filter-panel.css',
})
export class PlaceFilter {
  readonly place = input('');
  readonly changed = output<string>();

  private readonly resource = httpResource<PlaceCount[]>(() => '/api/places');
  protected readonly suggestions = computed(() =>
    this.resource.hasValue() ? this.resource.value().slice(0, MAX_SUGGESTIONS) : [],
  );

  protected readonly editing = signal(false);

  // A scan can find new places.
  reload(): void {
    this.resource.reload();
  }

  protected apply(event: Event, place: string): void {
    event.preventDefault();
    this.changed.emit(place.trim());
  }
}
