import { HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, computed, linkedSignal, output, signal } from '@angular/core';
import { FolderNamePipe } from './folder-name-pipe';

interface FolderListing {
  // Null for the list of places to start from.
  folder: string | null;
  parent: string | null;
  subfolders: string[];
}

// A browser does not tell a page where a selected folder is, so Brollo lists the folders itself.
@Component({
  selector: 'app-folder-browser',
  imports: [FolderNamePipe],
  templateUrl: './folder-browser.html',
  styleUrl: './folder-browser.css',
})
export class FolderBrowser {
  readonly selected = output<string>();

  private readonly path = signal<string | null>(null);
  private readonly resource = httpResource<FolderListing>(() => {
    const path = this.path();
    return { url: '/api/folders', params: { ...(path !== null && { path }) } };
  });

  // Keeps the old list until the next one is there.
  protected readonly listing = linkedSignal<FolderListing | undefined, FolderListing | undefined>({
    source: () => (this.resource.hasValue() ? this.resource.value() : undefined),
    computation: (listing, previous) => listing ?? previous?.value,
  });

  protected readonly problem = computed(() => {
    const error = this.resource.error();
    return (
      error &&
      ((error instanceof HttpErrorResponse && error.error?.errors?.path?.[0]) ||
        'The folders could not be loaded.')
    );
  });

  protected show(folder: string | null): void {
    this.path.set(folder);
    if (folder !== null) {
      this.selected.emit(folder);
    }
  }
}
