import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ModelForm } from './model-form';
import { ModelStore } from './model-store';
import { Download, ModelPart, Models } from './models.models';

const IDLE: Download = { running: false, done: 0, total: 0, error: null };

function part(id: string, changes: Partial<ModelPart> = {}): ModelPart {
  return {
    id,
    title: id,
    description: '',
    size: 100e6,
    downloaded: 0,
    isRequired: false,
    isSuggested: false,
    isInstalled: false,
    ...changes,
  };
}

const MODELS: Models = {
  canSearch: false,
  parts: [
    part('search', { size: 1.5e9, isRequired: true, isSuggested: true }),
    part('dutch', { isSuggested: true }),
    part('speech'),
    part('faces', { downloaded: 40e6 }),
    part('places', { isInstalled: true }),
  ],
  download: IDLE,
};

describe('ModelForm', () => {
  async function show(folder: string | null) {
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
    const http = TestBed.inject(HttpTestingController);
    const loaded = TestBed.inject(ModelStore).load();
    TestBed.tick();
    http.expectOne('/api/library').flush({ folder, knownFolders: [] });
    http.expectOne('/api/models').flush(MODELS);
    await loaded;
    const fixture = TestBed.createComponent(ModelForm);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const answer = async (download: Partial<Download>, canSearch = false) => {
      const request = await vi.waitFor(() => http.expectOne('/api/models'), { timeout: 3000 });
      request.flush({ ...MODELS, canSearch, download: { ...IDLE, ...download } });
      await fixture.whenStable();
    };
    return { fixture, http, assign, page, answer };
  }

  async function start({ http, page, fixture }: Awaited<ReturnType<typeof show>>) {
    page.querySelector<HTMLElement>('button[type=submit]')!.click();
    const request = http.expectOne({ method: 'POST', url: '/api/models' });
    request.flush(null, { status: 202, statusText: 'Accepted' });
    await fixture.whenStable();
    return request.request.body;
  }

  it('selects what is needed, suggested or was started before', async () => {
    const shown = await show(null);
    const boxes = [...shown.page.querySelectorAll<HTMLInputElement>('input')];

    expect(boxes.map((box) => box.checked)).toEqual([true, true, false, true]);
    expect(boxes.map((box) => box.disabled)).toEqual([true, false, false, false]);
    expect(shown.page.querySelector('button')!.textContent).toContain('1.7 GB');

    boxes[1].click();
    await shown.fixture.whenStable();
    expect(await start(shown)).toEqual({ parts: ['search', 'faces'] });
  });

  it('continues when the download is ready and Brollo has started again', async () => {
    const shown = await show('C:\\photos');
    await start(shown);
    await shown.answer({ running: true, done: 500e6, total: 1.7e9 });
    await vi.waitFor(() =>
      expect(shown.page.querySelector('p')!.textContent).toContain('Downloaded 500 MB of 1.7 GB'),
    );

    await shown.answer({ done: 1.7e9, total: 1.7e9 }, true);
    expect(shown.assign).not.toHaveBeenCalled();
    await shown.answer(IDLE, true);
    await vi.waitFor(() => expect(shown.assign).toHaveBeenCalledWith('/'));
  });

  it('shows why a download stopped', async () => {
    const shown = await show(null);
    await start(shown);
    await shown.answer({ done: 5, total: 10, error: 'Check your internet connection.' });

    await vi.waitFor(() =>
      expect(shown.page.querySelector('[role=alert]')!.textContent).toContain('internet'),
    );
    expect(shown.page.querySelector('button')!.disabled).toBe(false);
    expect(shown.assign).not.toHaveBeenCalled();
  });
});
