import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { PeopleStore } from './people-store';
import { PersonFaces, faceUrl } from './people.models';
import { ThemeToggle } from '../theme/theme-toggle';
import { PersonName } from './person-name';

const PAGE_SIZE = 200;

@Component({
  selector: 'app-person-page',
  imports: [PersonName, RouterLink, ThemeToggle],
  templateUrl: './person-page.html',
  styleUrls: ['./page.css', './person-page.css'],
})
export class PersonPage {
  private readonly router = inject(Router);
  protected readonly store = inject(PeopleStore);
  protected readonly faceUrl = faceUrl;

  // Filled by the router from /people/:id.
  readonly id = input.required<string>();

  protected readonly person = computed(() =>
    this.store.people().find((person) => person.id === Number(this.id())),
  );
  private readonly limit = linkedSignal({ source: this.id, computation: () => PAGE_SIZE });
  protected readonly loaded = httpResource<PersonFaces>(() => ({
    url: `/api/people/${this.id()}/faces`,
    params: { limit: this.limit() },
  }));

  // Keeps the faces on the page while more of them are loading.
  protected readonly group = linkedSignal<
    { id: string; loaded?: PersonFaces },
    PersonFaces | undefined
  >({
    source: () => ({
      id: this.id(),
      loaded: this.loaded.hasValue() ? this.loaded.value() : undefined,
    }),
    computation: ({ id, loaded }, previous) =>
      loaded ?? (previous?.source.id === id ? previous.value : undefined),
  });

  // The faces that are in the wrong group. Another person starts with none.
  protected readonly selected = linkedSignal<string, ReadonlySet<number>>({
    source: this.id,
    computation: () => new Set(),
  });
  protected readonly failed = signal(false);

  protected showMore(): void {
    this.limit.update((limit) => limit + PAGE_SIZE);
  }

  protected toggle(faceId: number): void {
    const selected = new Set(this.selected());
    if (!selected.delete(faceId)) {
      selected.add(faceId);
    }

    this.selected.set(selected);
  }

  protected async move(event: Event, name: string): Promise<void> {
    event.preventDefault();
    try {
      await this.store.moveFaces([...this.selected()], name.trim() || null);
    } catch {
      this.failed.set(true);
      return;
    }

    this.failed.set(false);
    if (this.selected().size === this.group()?.total) {
      void this.router.navigate(['/people']);
    } else {
      this.selected.set(new Set());
      this.loaded.reload();
    }
  }

  // The name can belong to another person, and then this one no longer exists.
  protected show(personId: number): void {
    void this.router.navigate(['/people', personId], { replaceUrl: true });
  }
}
