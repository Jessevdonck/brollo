import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { FolderStore } from '../library/folder-store';
import { Models } from './models.models';

const POLL_INTERVAL = 1000;

@Injectable({ providedIn: 'root' })
export class ModelStore {
  private readonly http = inject(HttpClient);
  private readonly folders = inject(FolderStore);
  private readonly current = signal<Models | null>(null);
  private readonly failed = signal(false);
  private readonly neededAtStart = signal<boolean | null>(null);

  readonly unreachable = this.failed.asReadonly();
  readonly download = computed(() => this.current()?.download ?? null);
  readonly available = computed(
    () => this.current()?.parts.filter((part) => !part.isInstalled) ?? [],
  );

  // A version of Brollo without this part has no use for the buttons around people.
  readonly canFindPeople = computed(() => {
    const models = this.current();
    return !models || models.parts.some((part) => part.id === 'faces' && part.isInstalled);
  });

  // Does not change when the download is ready, because Brollo still has to start again then.
  readonly missing = computed(() => this.neededAtStart() === true);
  readonly loading = computed(() => this.neededAtStart() === null);

  async load(): Promise<void> {
    while (!(await this.refresh())) {
      await this.wait();
    }
  }

  async start(parts: string[]): Promise<void> {
    await firstValueFrom(this.http.post('/api/models', { parts }));
    await this.load();
  }

  async stop(): Promise<void> {
    await firstValueFrom(this.http.delete('/api/models/download'));
  }

  // Returns true when everything was downloaded and Brollo uses it.
  async follow(): Promise<boolean> {
    while (this.download()?.running) {
      await this.wait();
      await this.refresh();
    }

    const { done, total, error } = this.download()!;
    if (error || done < total) {
      return false;
    }

    // Brollo starts again to use the new models, but only when a folder is open.
    while (this.folders.current() !== null && (this.unreachable() || this.download()!.total > 0)) {
      await this.wait();
      await this.refresh();
    }

    return true;
  }

  private async refresh(): Promise<boolean> {
    try {
      const models = await firstValueFrom(this.http.get<Models>('/api/models'));
      this.current.set(models);
      this.failed.set(false);
      this.neededAtStart.update((needed) => needed ?? !models.canSearch);
      return true;
    } catch {
      this.failed.set(true);
      return false;
    }
  }

  private wait(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL));
  }
}
