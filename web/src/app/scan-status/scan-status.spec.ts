import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ScanStatus } from './scan-status';

describe('ScanStatus', () => {
  async function render(lastResult: object): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ScanStatus);
    TestBed.inject(HttpTestingController)
      .expectOne('/api/index')
      .flush({ running: false, analysis: null, done: 0, total: 0, lastResult, error: null });
    await fixture.whenStable();
    return fixture.nativeElement;
  }

  async function show(lastResult: object): Promise<string> {
    const element = await render(lastResult);
    return element.querySelector('p')!.textContent.replace(/\s+/g, ' ').trim();
  }

  const RESULT = { analyzed: 1200, unchanged: 34, removed: 0, skipped: [], unreadableFolders: [] };

  it('counts the files', async () => {
    expect(await show(RESULT)).toBe('1,234 photos and videos.');
  });

  it('mentions what could not be read', async () => {
    const skipped = [{ path: 'a.jpg', reason: 'broken' }];

    const text = await show({ ...RESULT, skipped, unreadableFolders: ['b', 'c'] });

    expect(text).toBe('1,234 photos and videos. 1 file and 2 folders could not be read.');
  });

  it('names the files that could not be read once', async () => {
    const paths = ['a.jpg', 'a.jpg', ...Array.from({ length: 11 }, (_, i) => `trip/${i}.mp4`)];
    const skipped = paths.map((path) => ({ path, reason: 'broken' }));

    const element = await render({ ...RESULT, skipped });

    const lines = element.querySelector('button')!.title.split('\n');
    expect(lines[1]).toContain('12 files could not be read.');
    expect(lines.slice(2)).toEqual(['a.jpg', ...paths.slice(2, 11), 'and 2 more']);
  });
});
