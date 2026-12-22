import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PeopleStore } from './people-store';
import { faceUrl } from './people.models';
import { ThemeToggle } from '../theme/theme-toggle';
import { PersonName } from './person-name';

const PAGE_SIZE = 60;

@Component({
  selector: 'app-people-page',
  imports: [PersonName, RouterLink, ThemeToggle],
  templateUrl: './people-page.html',
  styleUrls: ['./page.css', './people-page.css'],
})
export class PeoplePage {
  protected readonly store = inject(PeopleStore);
  protected readonly faceUrl = faceUrl;

  private readonly limit = signal(PAGE_SIZE);
  protected readonly visible = computed(() => this.store.people().slice(0, this.limit()));
  protected readonly remaining = computed(() => this.store.people().length - this.visible().length);

  constructor() {
    // A scan can find new people while the page is closed.
    this.store.reload();
  }

  protected showMore(): void {
    this.limit.update((limit) => limit + PAGE_SIZE);
  }
}
