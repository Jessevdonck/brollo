import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FolderBrowser } from './folder-browser';

describe('FolderBrowser', () => {
  it('goes into a folder and back, and reports the selected folder', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(FolderBrowser);
    const selected: string[] = [];
    fixture.componentInstance.selected.subscribe((folder) => selected.push(folder));
    const page: HTMLElement = fixture.nativeElement;
    const names = () => [...page.querySelectorAll('li')].map((item) => item.textContent.trim());

    async function answer(path: string | null, body: object, status = 200): Promise<void> {
      TestBed.tick();
      const request = TestBed.inject(HttpTestingController).expectOne(
        ({ url, params }) => url === '/api/folders' && params.get('path') === path,
      );
      request.flush(body, { status, statusText: 'Done' });
      await fixture.whenStable();
    }

    await answer(null, { folder: null, parent: null, subfolders: ['D:\\'] });
    expect(names()).toEqual(['D:\\']);

    page.querySelector<HTMLElement>('li button')!.click();
    await answer('D:\\', { folder: 'D:\\', parent: null, subfolders: ['D:\\photos', 'D:\\work'] });
    expect(names()).toEqual(['photos', 'work']);

    page.querySelector<HTMLElement>('li button')!.click();
    await answer('D:\\photos', { errors: { path: ['Not allowed.'] } }, 400);
    expect(names()).toEqual(['photos', 'work']);
    expect(page.querySelector('[role=alert]')!.textContent).toBe('Not allowed.');

    page.querySelector<HTMLElement>('.up')!.click();
    await answer(null, { folder: null, parent: null, subfolders: ['D:\\'] });
    expect(names()).toEqual(['D:\\']);
    expect(selected).toEqual(['D:\\', 'D:\\photos']);
  });
});
