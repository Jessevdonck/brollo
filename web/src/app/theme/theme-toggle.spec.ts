import { TestBed } from '@angular/core/testing';
import { ThemeToggle } from './theme-toggle';

describe('ThemeToggle', () => {
  const page = document.documentElement;

  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
    page.style.colorScheme = '';
  });

  it('starts from the colors of the computer and remembers the choice', () => {
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    const button = TestBed.createComponent(ThemeToggle).nativeElement.querySelector('button');

    button.click();
    expect(page.style.colorScheme).toBe('light');

    button.click();
    expect(page.style.colorScheme).toBe('dark');
    expect(localStorage.getItem('theme')).toBe('dark');
  });
});
