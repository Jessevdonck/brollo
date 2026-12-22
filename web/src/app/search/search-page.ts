import { httpResource } from '@angular/common/http';
import {
  Component,
  booleanAttribute,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Params, Router } from '@angular/router';
import { FolderButton } from '../folder/folder-button';
import { MediaKind, SearchResult } from '../library/library.models';
import { ScanMonitor } from '../library/scan-monitor';
import { ModelStore } from '../models/model-store';
import { PeopleStore } from '../people/people-store';
import { ScanStatus } from '../scan-status/scan-status';
import { ThemeToggle } from '../theme/theme-toggle';
import { Viewer } from '../viewer/viewer';
import { DateFilter } from './date-filter';
import { KindFilter } from './kind-filter';
import { PeopleFilter } from './people-filter';
import { Period, toPeriod } from './period';
import { PlaceFilter } from './place-filter';
import { ResultGrid } from './result-grid';
import { ResultPages, SearchParams } from './result-pages';
import { ScrollEnd } from './scroll-end';
import { SearchAnimation } from './search-animation';
import { SearchBar } from './search-bar';
import { SizeSlider } from './size-slider';

const LOAD_AHEAD = 10;

function toKind(value?: string): MediaKind | null {
  return value === 'Photo' || value === 'Video' ? value : null;
}

@Component({
  selector: 'app-search-page',
  imports: [
    DateFilter,
    FolderButton,
    KindFilter,
    PeopleFilter,
    PlaceFilter,
    ResultGrid,
    ScanStatus,
    ScrollEnd,
    SearchAnimation,
    SearchBar,
    SizeSlider,
    ThemeToggle,
    Viewer,
  ],
  templateUrl: './search-page.html',
  styleUrl: './search-page.css',
})
export class SearchPage {
  private readonly router = inject(Router);
  private readonly monitor = inject(ScanMonitor);
  private readonly people = inject(PeopleStore);
  protected readonly models = inject(ModelStore);
  private readonly placeFilter = viewChild.required(PlaceFilter);

  protected readonly scanning = computed(() => {
    const status = this.monitor.status();
    return status?.running === true && status.analysis === null;
  });

  // Changes when a part of the scan ends, because there can be new results then.
  private readonly scanPart = computed(() => {
    const status = this.monitor.status();
    return status?.running ? (status.analysis ?? 'files') : null;
  });

  // Filled by the router from the address, such as ?q=forest&person=3&from=2024-07-01.
  readonly q = input<string>();
  readonly person = input<string>();
  readonly from = input<string>();
  readonly to = input<string>();
  readonly kind = input(null, { transform: toKind });
  // Searches for a name as a word, instead of for that person.
  readonly literal = input(false, { transform: booleanAttribute });
  readonly place = input('', { transform: (value?: string) => value?.trim() ?? '' });

  protected readonly period = computed(() => toPeriod(this.from(), this.to()));

  protected readonly query = computed(() => this.q()?.trim() ?? '');

  protected readonly personId = computed(() => Number(this.person()) || null);

  private readonly recognizedPeople = httpResource<{ name: string }[]>(() =>
    this.query() && !this.literal()
      ? { url: '/api/search/people', params: { query: this.query() } }
      : undefined,
  );
  protected readonly recognized = computed(() =>
    this.recognizedPeople.hasValue()
      ? this.recognizedPeople
          .value()
          .map((person) => person.name)
          .join(', ')
      : '',
  );

  protected readonly params = computed<SearchParams>(() => {
    const [query, person] = [this.query(), this.personId()];
    const { from, to } = this.period();
    const [place, kind] = [this.place(), this.kind()];
    return {
      ...(query && { query }),
      ...(query && this.literal() && { literal: true }),
      ...(person && { person }),
      ...(from && { from }),
      ...(to && { to }),
      ...(place && { place }),
      ...(kind && { kind }),
    };
  });

  protected readonly results = new ResultPages(this.params);

  // The position of the opened result. A new search closes it.
  protected readonly opened = linkedSignal<unknown, number | null>({
    source: this.params,
    computation: () => null,
  });

  // A copy, so the list does not change while a photo or video is open.
  protected readonly openedResults = signal<SearchResult[]>([]);

  private hasNewFiles = false;

  constructor() {
    let previous: string | null = null;
    effect(() => {
      const current = this.scanPart();
      if (previous !== null && previous !== current) {
        this.hasNewFiles = true;
      }

      previous = current;
      // Starting over would take away the photos someone scrolled to.
      if (this.hasNewFiles && this.opened() === null && !this.results.isExtended()) {
        this.hasNewFiles = false;
        untracked(() => {
          this.results.first.reload();
          this.people.reload();
          this.placeFilter().reload();
        });
      }
    });
  }

  protected search(query: string): void {
    if (query === this.query()) {
      this.results.first.reload();
    } else {
      this.changeFilter({ q: query || null, literal: null });
    }
  }

  protected setLiteral(literal: boolean): void {
    this.changeFilter({ literal: literal || null });
  }

  protected setKind(kind: MediaKind | null): void {
    this.changeFilter({ kind });
  }

  protected setPerson(person: number | null): void {
    this.changeFilter({ person });
  }

  protected setPeriod({ from, to }: Period): void {
    this.changeFilter({ from: from || null, to: to || null });
  }

  protected setPlace(place: string): void {
    this.changeFilter({ place: place || null });
  }

  protected open(index: number): void {
    this.openedResults.set(this.results.all());
    this.show(index);
  }

  // Loads more in time, so walking through the photos does not stop at the last one that was loaded.
  protected show(index: number | null): void {
    this.opened.set(index);
    if (index !== null && index >= this.openedResults().length - LOAD_AHEAD) {
      void this.loadMore();
    }
  }

  protected async loadMore(): Promise<void> {
    const count = this.results.all().length;
    const isAdded = await this.results.loadMore();
    if (isAdded && this.opened() !== null) {
      const added = this.results.all().slice(count);
      this.openedResults.update((results) => [...results, ...added]);
    }
  }

  private changeFilter(queryParams: Params): void {
    void this.router.navigate([], { queryParams, queryParamsHandling: 'merge' });
  }
}
