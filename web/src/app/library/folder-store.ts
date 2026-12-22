import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, computed, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

const RETRY_INTERVAL = 300;
const MAX_WAIT = 60_000;

export class FolderTimeoutError extends Error {}

interface Library {
  // Null until someone chooses a folder.
  folder: string | null;
  knownFolders: string[];
}

@Injectable({ providedIn: 'root' })
export class FolderStore {
  private readonly http = inject(HttpClient);
  private readonly resource = httpResource<Library>(() => '/api/library');
  private readonly library = computed(() =>
    this.resource.hasValue() ? this.resource.value() : undefined,
  );

  readonly loading = this.resource.isLoading;
  readonly current = computed(() => this.library()?.folder ?? null);
  readonly missing = computed(() => this.library()?.folder === null);
  readonly others = computed(
    () => this.library()?.knownFolders.filter((folder) => folder !== this.current()) ?? [],
  );

  // Brollo starts again with the new folder, so this waits until it answers with that folder.
  async open(folder: string): Promise<void> {
    const response = await firstValueFrom(
      this.http.put('/api/library', { folder }, { observe: 'response' }),
    );
    if (response.status !== 202) {
      return;
    }

    const deadline = Date.now() + MAX_WAIT;
    while (!(await this.hasChanged())) {
      if (Date.now() > deadline) {
        throw new FolderTimeoutError();
      }

      await new Promise((resolve) => setTimeout(resolve, RETRY_INTERVAL));
    }
  }

  private async hasChanged(): Promise<boolean> {
    try {
      const library = await firstValueFrom(this.http.get<Library>('/api/library'));
      return library.folder !== this.current();
    } catch {
      return false;
    }
  }
}
