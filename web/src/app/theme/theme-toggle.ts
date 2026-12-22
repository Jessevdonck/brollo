import { Component } from '@angular/core';

const STORAGE_KEY = 'theme';

// Follows the computer until someone chooses. The script in index.html applies that choice before the page appears.
@Component({
  selector: 'app-theme-toggle',
  templateUrl: './theme-toggle.html',
})
export class ThemeToggle {
  protected toggle(): void {
    const current =
      localStorage.getItem(STORAGE_KEY) ??
      (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
    const theme = current === 'dark' ? 'light' : 'dark';
    localStorage.setItem(STORAGE_KEY, theme);
    document.documentElement.style.colorScheme = theme;
  }
}
