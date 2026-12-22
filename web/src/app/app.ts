import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { FolderForm } from './folder/folder-form';
import { FolderStore } from './library/folder-store';
import { PageConnection } from './library/page-connection';
import { Logo } from './logo/logo';
import { ModelForm } from './models/model-form';
import { ModelStore } from './models/model-store';

@Component({
  selector: 'app-root',
  imports: [FolderForm, Logo, ModelForm, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly folders = inject(FolderStore);
  protected readonly models = inject(ModelStore);

  constructor() {
    inject(PageConnection).start();
    void this.models.load();
  }
}
