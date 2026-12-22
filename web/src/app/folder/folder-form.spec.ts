import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FolderForm } from './folder-form';

const LIBRARY = { folder: 'C:\\a', knownFolders: ['C:\\a', 'C:\\trips\\b'] };

describe('FolderForm', () => {
  async function show(canPickFolder = false) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const assign = vi.fn();
    TestBed.overrideProvider(DOCUMENT, {
      useValue: new Proxy(document, {
        get(target, key) {
          const value = key === 'location' ? { assign } : Reflect.get(target, key, target);
          return typeof value === 'function' ? value.bind(target) : value;
        },
      }),
    });
    const fixture = TestBed.createComponent(FolderForm);
    const http = TestBed.inject(HttpTestingController);
    TestBed.tick();
    http.expectOne('/api/library').flush({ ...LIBRARY, canPickFolder });
    await fixture.whenStable();
    return { fixture, http, assign, page: fixture.nativeElement as HTMLElement };
  }

  it('opens a folder that was used before and waits until it is there', async () => {
    const { http, assign, page } = await show();
    const folders = page.querySelectorAll<HTMLElement>('li button');
    expect([...folders[0].children].map((line) => line.textContent)).toEqual(['b', 'C:\\trips\\b']);

    folders[0].click();
    const request = http.expectOne({ method: 'PUT', url: '/api/library' });
    expect(request.request.body).toEqual({ folder: 'C:\\trips\\b' });
    request.flush(null, { status: 202, statusText: 'Accepted' });

    (await vi.waitFor(() => http.expectOne('/api/library'))).flush(LIBRARY);
    (await vi.waitFor(() => http.expectOne('/api/library'))).error(new ProgressEvent('error'));
    const last = await vi.waitFor(() => http.expectOne('/api/library'));
    expect(assign).not.toHaveBeenCalled();
    last.flush({ ...LIBRARY, folder: 'C:\\trips\\b' });
    await vi.waitFor(() => expect(assign).toHaveBeenCalledWith('/'));
  });

  it('opens the folder that was chosen in the window of Windows', async () => {
    const { fixture, http, page } = await show(true);
    const browse = page.querySelector<HTMLButtonElement>('button[type=button]')!;
    const pick = () => http.expectOne(({ url }) => url === '/api/folders/pick');

    browse.click();
    fixture.detectChanges();
    expect(browse.disabled).toBe(true);
    const request = pick();
    expect(request.request.params.get('start')).toBe('C:\\a');
    request.flush({ folder: null });
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(browse.disabled).toBe(false);
    });

    browse.click();
    pick().flush({ folder: 'D:\\photos' });
    const open = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: '/api/library' }));
    expect(open.request.body).toEqual({ folder: 'D:\\photos' });
  });

  it('lists the folders on the page when there is no window', async () => {
    const { fixture, http, page } = await show(true);

    page.querySelector<HTMLElement>('button[type=button]')!.click();
    http
      .expectOne(({ url }) => url === '/api/folders/pick')
      .flush(null, { status: 404, statusText: 'Not Found' });

    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(page.querySelector('app-folder-browser')).not.toBeNull();
    });
  });

  it('stops waiting when Brollo does not come back', async () => {
    const { fixture, http, assign, page } = await show();
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
    try {
      page.querySelector<HTMLElement>('li button')!.click();
      http
        .expectOne({ method: 'PUT', url: '/api/library' })
        .flush(null, { status: 202, statusText: 'Accepted' });
      await vi.advanceTimersByTimeAsync(0);
      http.expectOne('/api/library').error(new ProgressEvent('error'));
      await vi.advanceTimersByTimeAsync(0);
      vi.setSystemTime(Date.now() + 61_000);
      await vi.advanceTimersByTimeAsync(300);
      http.expectOne('/api/library').error(new ProgressEvent('error'));
      await vi.advanceTimersByTimeAsync(0);
      fixture.detectChanges();

      expect(page.querySelector('[role=alert]')!.textContent).toContain('within a minute');
      expect(assign).not.toHaveBeenCalled();
    } finally {
      vi.useRealTimers();
    }
  });

  it('says why a folder can not be opened', async () => {
    const { fixture, http, page } = await show();
    const field = page.querySelector('input')!;
    field.value = 'C:\\missing';
    field.dispatchEvent(new Event('input'));
    page.querySelector<HTMLElement>('button[type=submit]')!.click();

    http
      .expectOne({ method: 'PUT', url: '/api/library' })
      .flush(
        { errors: { folder: ['This folder does not exist.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(page.querySelector('[role=alert]')!.textContent).toBe('This folder does not exist.');
    });
    expect(field.disabled).toBe(false);
  });
});
