import { Component, inject, signal } from '@angular/core';
import { FolderStore } from '../library/folder-store';
import { ModelForm } from '../models/model-form';
import { ModelStore } from '../models/model-store';
import { FolderForm } from './folder-form';

@Component({
  selector: 'app-folder-button',
  imports: [FolderForm, ModelForm],
  templateUrl: './folder-button.html',
  styleUrl: './folder-button.css',
})
export class FolderButton {
  protected readonly store = inject(FolderStore);
  protected readonly models = inject(ModelStore);
  protected readonly visible = signal(false);

  protected show(dialog: HTMLDialogElement): void {
    this.visible.set(true);
    dialog.showModal();
  }
}
