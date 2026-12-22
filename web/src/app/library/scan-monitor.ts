import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { IndexingStatus } from './library.models';

const POLL_INTERVAL = 2000;

@Injectable({ providedIn: 'root' })
export class ScanMonitor {
  private readonly http = inject(HttpClient);
  private readonly current = signal<IndexingStatus | null>(null);
  private readonly failed = signal(false);
  private polling = false;

  readonly status = this.current.asReadonly();
  readonly unreachable = this.failed.asReadonly();

  // Follows a running scan until it ends.
  async watch(): Promise<void> {
    if (this.polling) {
      return;
    }

    this.polling = true;
    try {
      while (await this.refresh()) {
        await new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL));
      }
    } finally {
      this.polling = false;
    }
  }

  async startScan(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/index', null));
    } catch {
      this.failed.set(true);
      await this.watch();
      return;
    }

    this.current.update((status) => status && { ...status, running: true, done: 0, total: 0 });
    await this.watch();
  }

  private async refresh(): Promise<boolean> {
    try {
      const status = await firstValueFrom(this.http.get<IndexingStatus>('/api/index'));
      this.current.set(status);
      this.failed.set(false);
      return status.running;
    } catch {
      this.failed.set(true);
      return true;
    }
  }
}
