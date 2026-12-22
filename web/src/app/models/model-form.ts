import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { FileSizePipe } from './file-size-pipe';
import { ModelStore } from './model-store';

@Component({
  selector: 'app-model-form',
  imports: [FileSizePipe],
  templateUrl: './model-form.html',
  styleUrl: './model-form.css',
})
export class ModelForm {
  private readonly document = inject(DOCUMENT);
  protected readonly store = inject(ModelStore);
  protected readonly download = this.store.download;

  // A download that was stopped before is selected again.
  protected readonly selected = linkedSignal<ReadonlySet<string>>(
    () =>
      new Set(
        this.store
          .available()
          .filter((part) => part.isRequired || part.isSuggested || part.downloaded > 0)
          .map((part) => part.id),
      ),
  );
  protected readonly remaining = computed(() =>
    this.store
      .available()
      .filter((part) => this.selected().has(part.id))
      .reduce((sum, part) => sum + part.size - part.downloaded, 0),
  );
  protected readonly starting = signal(false);
  protected readonly finishing = signal(false);
  protected readonly problem = signal('');

  constructor() {
    if (this.download()?.running) {
      void this.follow();
    }
  }

  protected toggle(id: string): void {
    this.selected.update((selected) => {
      const changed = new Set(selected);
      if (!changed.delete(id)) {
        changed.add(id);
      }

      return changed;
    });
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.starting.set(true);
    this.problem.set('');
    try {
      await this.store.start([...this.selected()]);
      await this.follow();
    } catch (error) {
      this.problem.set(
        (error instanceof HttpErrorResponse && error.error?.errors?.parts?.[0]) ||
          'The download could not start. Check that Brollo is running and try again.',
      );
    } finally {
      this.starting.set(false);
    }
  }

  protected async stop(): Promise<void> {
    try {
      await this.store.stop();
    } catch {
      // The line above the button already says when Brollo is not running.
    }
  }

  private async follow(): Promise<void> {
    this.finishing.set(true);
    const isReady = await this.store.follow();
    this.finishing.set(isReady);
    if (isReady) {
      this.document.location.assign('/');
    }
  }
}
