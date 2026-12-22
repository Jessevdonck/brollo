import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PeopleStore } from '../people/people-store';
import { faceUrl } from '../people/people.models';
import { FilterMenu } from './filter-menu';

const MAX_SHOWN = 24;

// Without capitals and accents, so "zoe" finds "Zoë".
function simplify(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().trim();
}

@Component({
  selector: 'app-people-filter',
  imports: [FilterMenu, RouterLink],
  templateUrl: './people-filter.html',
  styleUrls: ['./filter-panel.css', './people-filter.css'],
})
export class PeopleFilter {
  protected readonly store = inject(PeopleStore);
  protected readonly faceUrl = faceUrl;

  readonly personId = input<number | null>(null);
  readonly changed = output<number | null>();

  protected readonly open = signal(false);
  protected readonly searchable = computed(() => this.store.people().length > MAX_SHOWN);

  // Starts empty every time the panel opens.
  protected readonly text = linkedSignal({ source: this.open, computation: () => '' });
  protected readonly found = computed(() => {
    const text = simplify(this.text());
    return text
      ? this.store.people().filter((person) => simplify(person.name ?? '').includes(text))
      : this.store.people();
  });
  // The people with a name are at the start of the list.
  protected readonly shown = computed(() => this.found().slice(0, MAX_SHOWN));

  protected readonly name = computed(
    () => this.store.people().find((person) => person.id === this.personId())?.name,
  );
}
