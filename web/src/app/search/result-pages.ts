import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Signal, computed, inject, linkedSignal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SearchResult } from '../library/library.models';

export const PAGE_SIZE = 200;

export type SearchParams = Record<string, string | number | boolean>;

// The results of a search, which arrive in parts.
export class ResultPages {
  private readonly http = inject(HttpClient);

  readonly first = httpResource<SearchResult[]>(() => ({
    url: '/api/search',
    params: { limit: PAGE_SIZE, ...this.params() },
  }));

  private readonly firstPage = computed(() =>
    this.first.hasValue() ? this.first.value() : undefined,
  );

  // Another first page starts over.
  private readonly pages = linkedSignal(() => {
    const page = this.firstPage();
    return page ? [page] : [];
  });

  // New files move the others to a later part, so a file can arrive twice.
  readonly all = computed(() => [
    ...new Map(
      this.pages()
        .flat()
        .map((result) => [result.fileId, result]),
    ).values(),
  ]);

  readonly hasMore = computed(() => this.pages().at(-1)?.length === PAGE_SIZE);
  readonly isExtended = computed(() => this.pages().length > 1);
  readonly failed = linkedSignal({ source: this.firstPage, computation: () => false });
  private readonly loading = linkedSignal({ source: this.firstPage, computation: () => false });

  constructor(private readonly params: Signal<SearchParams>) {}

  // Tells if a part was added to the current results.
  async loadMore(): Promise<boolean> {
    if (this.loading() || !this.hasMore()) {
      return false;
    }

    const firstPage = this.firstPage();
    const params = { limit: PAGE_SIZE, ...this.params(), offset: this.pages().flat().length };
    this.loading.set(true);
    this.failed.set(false);
    try {
      const page = await firstValueFrom(this.http.get<SearchResult[]>('/api/search', { params }));
      if (firstPage !== this.firstPage()) {
        return false;
      }

      this.pages.update((pages) => [...pages, page]);
      return true;
    } catch (error) {
      if (!(error instanceof HttpErrorResponse)) {
        throw error;
      }

      if (firstPage === this.firstPage()) {
        this.failed.set(true);
      }

      return false;
    } finally {
      // Another search can be loading its own part by now.
      if (firstPage === this.firstPage()) {
        this.loading.set(false);
      }
    }
  }
}
