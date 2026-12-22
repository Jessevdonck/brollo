import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  ElementRef,
  afterRenderEffect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { PeopleStore } from './people-store';
import { Person } from './people.models';

// Shows a name that turns into a text field after a click.
@Component({
  selector: 'app-person-name',
  templateUrl: './person-name.html',
  styleUrl: './person-name.css',
})
export class PersonName {
  protected readonly store = inject(PeopleStore);
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');
  private readonly refusal = viewChild<ElementRef<HTMLButtonElement>>('no');

  readonly person = input.required<Person>();
  readonly renamed = output<number>();

  protected readonly editing = signal(false);
  protected readonly failed = signal(false);

  // A name that someone else already has. Saving it puts both people together, which has no undo.
  protected readonly existingName = signal<string | null>(null);

  constructor() {
    afterRenderEffect(() => {
      this.field()?.nativeElement.focus();
      this.field()?.nativeElement.select();
    });
    afterRenderEffect(() => this.refusal()?.nativeElement.focus());
  }

  protected edit(): void {
    this.failed.set(false);
    this.editing.set(true);
  }

  protected stop(): void {
    this.failed.set(false);
    this.editing.set(false);
    this.existingName.set(null);
  }

  protected async submit(event: Event, text: string): Promise<void> {
    event.preventDefault();
    const name = text.trim();
    if (name === (this.person().name ?? '')) {
      this.stop();
    } else if (!name) {
      await this.remove();
    } else {
      await this.save(name, false);
    }
  }

  protected async remove(): Promise<void> {
    try {
      await this.store.removeName(this.person().id);
      this.stop();
    } catch {
      this.failed.set(true);
    }
  }

  protected async save(name: string, joinExisting: boolean): Promise<void> {
    try {
      this.renamed.emit(await this.store.setName(this.person().id, name, joinExisting));
      this.stop();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 409) {
        this.failed.set(false);
        this.existingName.set(name);
      } else {
        this.failed.set(true);
      }
    }
  }
}
