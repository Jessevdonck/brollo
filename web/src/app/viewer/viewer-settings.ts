import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'show-description';

@Injectable({ providedIn: 'root' })
export class ViewerSettings {
  private readonly shown = signal(localStorage.getItem(STORAGE_KEY) === 'true');

  readonly showDescription = this.shown.asReadonly();

  toggleDescription(): void {
    this.shown.update((shown) => !shown);
    localStorage.setItem(STORAGE_KEY, String(this.shown()));
  }
}
