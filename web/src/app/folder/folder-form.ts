import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  ElementRef,
  afterNextRender,
  inject,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { FolderStore, FolderTimeoutError } from '../library/folder-store';
import { FolderBrowser } from './folder-browser';
import { FolderNamePipe } from './folder-name-pipe';

@Component({
  selector: 'app-folder-form',
  imports: [FolderBrowser, FolderNamePipe],
  templateUrl: './folder-form.html',
  styleUrl: './folder-form.css',
})
export class FolderForm {
  private readonly document = inject(DOCUMENT);
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');
  protected readonly store = inject(FolderStore);

  protected readonly path = linkedSignal(() => this.store.current() ?? '');
  protected readonly browsing = linkedSignal(
    () => !this.store.canPick() && this.store.others().length === 0,
  );
  protected readonly picking = signal(false);
  protected readonly opening = signal(false);
  protected readonly problem = signal('');

  constructor() {
    afterNextRender(() => {
      this.field().nativeElement.focus();
      this.field().nativeElement.select();
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    void this.open(this.path());
  }

  protected async browse(): Promise<void> {
    if (!this.store.canPick()) {
      this.browsing.update((browsing) => !browsing);
      return;
    }

    this.picking.set(true);
    try {
      const folder = await this.store.pick();
      if (folder !== null) {
        this.path.set(folder);
        await this.open(folder);
      }
    } catch {
      this.browsing.set(true);
    } finally {
      this.picking.set(false);
    }
  }

  protected async open(folder: string): Promise<void> {
    this.opening.set(true);
    this.problem.set('');
    try {
      await this.store.open(folder);
      // Everything on the page belongs to the old folder, also the filters in the address.
      this.document.location.assign('/');
    } catch (error) {
      this.opening.set(false);
      this.problem.set(this.explain(error));
    }
  }

  private explain(error: unknown): string {
    if (error instanceof FolderTimeoutError) {
      return 'Brollo did not open the folder within a minute. Check that it is still running, or start it again.';
    }

    return (
      (error instanceof HttpErrorResponse && error.error?.errors?.folder?.[0]) ||
      'The folder could not be opened. Check that Brollo is running and try again.'
    );
  }
}
