import { HttpParams, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { FolderStore } from '../library/folder-store';
import { SearchResult } from '../library/library.models';
import { Person } from '../people/people.models';
import { SearchPage } from './search-page';

const PHOTO: SearchResult = {
  fileId: 1,
  path: 'trip/a.jpg',
  kind: 'Photo',
  moments: [],
  version: 'a1',
};
const VIDEO: SearchResult = {
  fileId: 2,
  path: 'trip/b.mp4',
  kind: 'Video',
  moments: [{ timestamp: 75, text: null }],
  version: 'b1',
};

const ANNA: Person = { id: 3, name: 'Anna', fileCount: 2, coverFaceId: 12 };

const PLACES = [
  { label: 'Belgium', fileCount: 2 },
  { label: 'Ghent, Flanders, Belgium', fileCount: 1 },
];

const IDLE = { running: false, analysis: null, done: 0, total: 0, lastResult: null, error: null };

describe('SearchPage', () => {
  beforeAll(() => {
    // jsdom does not have this.
    HTMLDialogElement.prototype.showModal ??= () => {};
  });

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: '', component: SearchPage }], withComponentInputBinding()),
        { provide: FolderStore, useValue: { current: signal('C:\\a') } },
      ],
    });
  });

  async function open(
    url: string,
    results: SearchResult[] = [PHOTO],
    places = PLACES,
    recognized: object[] = [],
  ): Promise<HTMLElement> {
    const harness = await RouterTestingHarness.create(url);
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/index').flush(IDLE);
    TestBed.tick();
    http.expectOne('/api/people').flush([ANNA]);
    http.expectOne('/api/places').flush(places);
    http.expectOne((request) => request.url === '/api/search').flush(results);
    http
      .match((request) => request.url === '/api/search/people')
      .forEach((request) => request.flush(recognized));
    await harness.fixture.whenStable();

    harness.detectChanges();
    return harness.routeNativeElement!;
  }

  function nextSearch(): HttpParams {
    TestBed.tick();
    return TestBed.inject(HttpTestingController).expectOne(
      (request) => request.url === '/api/search',
    ).request.params;
  }

  it('starts with the newest files', async () => {
    const page = await open('/', [PHOTO, VIDEO]);

    expect(page.querySelectorAll('app-result-grid img')).toHaveLength(2);
  });

  it('shows only videos', async () => {
    const page = await open('/?q=forest');
    const videos = [...page.querySelectorAll<HTMLElement>('app-kind-filter button')].at(-1)!;
    videos.click();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest&kind=Video'));

    expect(nextSearch().get('kind')).toBe('Video');
    await vi.waitFor(() => expect(videos.getAttribute('aria-pressed')).toBe('true'));
  });

  it('filters on a person and can show everyone again', async () => {
    const page = await open('/?q=forest');
    const filter = page.querySelector('app-people-filter')!;
    filter.querySelector<HTMLElement>('button')!.click();
    await vi.waitFor(() => expect(filter.querySelector('li button')).not.toBeNull());
    filter.querySelector<HTMLElement>('li button')!.click();

    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest&person=3'));
    expect(nextSearch().get('person')).toBe('3');
    await vi.waitFor(() => expect(filter.querySelector('.active')?.textContent).toContain('Anna'));
    filter.querySelector<HTMLElement>('.clear')!.click();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest'));
  });

  it('tells which person it recognized and can search for the word instead', async () => {
    const page = await open('/?q=anna', [PHOTO], PLACES, [{ id: 3, name: 'Anna' }]);
    expect(page.querySelector('.note')?.textContent).toContain('Recognized Anna.');

    page.querySelector<HTMLElement>('.note .link')!.click();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=anna&literal=true'));

    expect(nextSearch().get('literal')).toBe('true');
    page.querySelector<HTMLInputElement>('input')!.value = 'forest';
    page.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true }));
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest'));
  });

  it('keeps the shape of a photo', async () => {
    const page = await open('/');
    const image = page.querySelector<HTMLImageElement>('app-result-grid img')!;
    vi.spyOn(image, 'naturalWidth', 'get').mockReturnValue(300);
    vi.spyOn(image, 'naturalHeight', 'get').mockReturnValue(400);

    image.dispatchEvent(new Event('load'));

    expect(image.closest('li')!.style.getPropertyValue('--ratio')).toBe('0.75');
  });

  it('shows a video at its best moment', async () => {
    const page = await open('/?q=forest', [PHOTO, VIDEO]);

    const images = [...page.querySelectorAll('app-result-grid img')];
    expect(images.map((image) => image.getAttribute('src'))).toEqual([
      '/api/files/1/thumbnail?at=0&size=Small',
      '/api/files/2/thumbnail?at=75&size=Small',
    ]);
    expect(page.querySelector('app-result-grid')?.textContent).toContain('1:15');
  });

  it('shows the photos of one person', async () => {
    const page = await open('/?person=3', [PHOTO]);

    expect(page.querySelector('app-people-filter .active')?.textContent).toContain('Anna');
    expect(page.querySelectorAll('app-result-grid img')).toHaveLength(1);
  });

  it('keeps the person when the text changes', async () => {
    const page = await open('/?person=3', [PHOTO]);
    page.querySelector<HTMLInputElement>('input')!.value = 'forest';
    page.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true }));
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?person=3&q=forest'));

    const params = nextSearch();
    expect([params.get('query'), params.get('person')]).toEqual(['forest', '3']);
  });

  it('filters on a period, also when the days are in the wrong order', async () => {
    const page = await open('/?q=forest', [PHOTO]);
    page.querySelector<HTMLElement>('app-date-filter button')!.click();
    await vi.waitFor(() => expect(page.querySelector('app-date-filter form')).not.toBeNull());
    const [from, to] = page.querySelectorAll<HTMLInputElement>('app-date-filter input');
    from.value = '2024-07-31';
    to.value = '2024-07-01';
    page
      .querySelector('app-date-filter form')!
      .dispatchEvent(new Event('submit', { bubbles: true }));

    await vi.waitFor(() =>
      expect(TestBed.inject(Router).url).toBe('/?q=forest&from=2024-07-01&to=2024-07-31'),
    );
    const params = nextSearch();
    expect([params.get('from'), params.get('to')]).toEqual(['2024-07-01', '2024-07-31']);
  });

  it.each(['/?place=%20', '/?from=abc', '/?kind=Song'])('ignores %s', async (url) => {
    await RouterTestingHarness.create(url);

    expect(nextSearch().keys()).toEqual(['limit']);
  });

  it('can still open the place filter when no file has a place', async () => {
    const page = await open('/', [PHOTO], []);

    page.querySelector<HTMLButtonElement>('app-place-filter button')?.click();
    await new Promise((done) => setTimeout(done));

    expect(page.querySelector('app-place-filter')?.textContent).toContain('No places found yet.');
  });

  it('filters on a place and can show every place again', async () => {
    const page = await open('/?q=forest', [PHOTO]);
    const filter = page.querySelector('app-place-filter')!;
    filter.querySelector<HTMLElement>('button')!.click();
    await vi.waitFor(() => expect(filter.querySelector('form')).not.toBeNull());
    expect(document.activeElement).toBe(filter.querySelector('input'));
    expect(filter.querySelectorAll('option')).toHaveLength(2);
    filter.querySelector('input')!.value = ' Belgium ';
    filter.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true }));

    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest&place=Belgium'));
    const params = nextSearch();
    expect(params.get('place')).toBe('Belgium');
    expect(document.activeElement).toBe(filter.querySelector('button'));
    expect(filter.querySelector('.active')?.textContent).toContain('Belgium');
    filter.querySelector<HTMLElement>('.clear')!.click();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/?q=forest'));
  });

  it('closes the dates after a click next to them', async () => {
    const page = await open('/');
    const button = page.querySelector<HTMLElement>('app-date-filter button')!;
    document.body.append(page);
    button.click();
    await vi.waitFor(() => expect(page.querySelector('app-date-filter form')).not.toBeNull());

    page.querySelector<HTMLElement>('app-date-filter input')!.click();
    TestBed.tick();
    expect(page.querySelector('app-date-filter form')).not.toBeNull();
    document.body.click();
    TestBed.tick();

    expect(page.querySelector('app-date-filter form')).toBeNull();
  });

  it('shows that it is searching', async () => {
    const harness = await RouterTestingHarness.create('/?q=forest');
    harness.detectChanges();

    expect(harness.routeNativeElement?.querySelector('main')?.textContent).toContain('Searching');
  });

  it('explains that the search failed', async () => {
    const harness = await RouterTestingHarness.create('/?q=forest');
    TestBed.tick();
    TestBed.inject(HttpTestingController).expectOne('/api/people').flush([]);
    TestBed.inject(HttpTestingController).expectOne('/api/places').flush([]);
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url === '/api/search/people')
      .flush([]);
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url === '/api/search')
      .flush(null, { status: 500, statusText: 'Error' });
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(harness.routeNativeElement?.querySelector('[role=alert]')?.textContent).toContain(
      'The search did not work',
    );
  });

  describe('during a scan', () => {
    let harness: RouterTestingHarness;
    let http: HttpTestingController;
    const isSearch = (request: { url: string }) => request.url === '/api/search';
    const images = () => harness.routeNativeElement!.querySelectorAll('app-result-grid img');

    beforeEach(async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      harness = await RouterTestingHarness.create('/?q=forest');
      http = TestBed.inject(HttpTestingController);
      http.expectOne('/api/index').flush({ ...IDLE, running: true });
    });

    afterEach(() => vi.useRealTimers());

    async function answerSearch(results: SearchResult[]): Promise<void> {
      TestBed.tick();
      http.expectOne(isSearch).flush(results);
      await vi.advanceTimersByTimeAsync(0);
      harness.detectChanges();
    }

    async function endScan(): Promise<void> {
      await vi.advanceTimersByTimeAsync(2000);
      http.expectOne('/api/index').flush(IDLE);
      await vi.advanceTimersByTimeAsync(0);
      TestBed.tick();
    }

    it('searches again when the scan ends', async () => {
      await answerSearch([]);
      expect(harness.routeNativeElement?.textContent).toContain('Nothing found yet');

      await endScan();
      await answerSearch([PHOTO]);

      expect(images()).toHaveLength(1);
    });

    it('waits with searching again until the open photo is closed', async () => {
      await answerSearch([PHOTO, VIDEO]);
      harness.routeNativeElement!.querySelector<HTMLElement>('app-result-grid button')!.click();
      harness.detectChanges();

      await endScan();
      http.expectNone(isSearch);
      harness
        .routeNativeElement!.querySelector('app-viewer dialog')!
        .dispatchEvent(new Event('close'));
      await answerSearch([VIDEO]);

      expect(images()).toHaveLength(1);
    });
  });

  describe('with more than one part', () => {
    const files = (start: number, count: number): SearchResult[] =>
      Array.from({ length: count }, (_, index) => ({ ...PHOTO, fileId: start + index }));
    let reachEnd: () => void;

    beforeEach(() => {
      vi.stubGlobal(
        'IntersectionObserver',
        class {
          constructor(callback: (entries: object[]) => void) {
            reachEnd = () => callback([{ isIntersecting: true }]);
          }
          observe() {}
          disconnect() {}
        },
      );
    });

    afterEach(() => vi.unstubAllGlobals());

    const nextPart = () =>
      TestBed.inject(HttpTestingController).expectOne((request) => request.params.has('offset'));

    it('loads more at the end, without files that arrive twice', async () => {
      const page = await open('/?q=forest', files(1, 200));
      reachEnd();
      reachEnd();
      const request = nextPart();
      expect(request.request.params.get('offset')).toBe('200');
      expect(request.request.params.get('query')).toBe('forest');
      request.flush(files(200, 3));

      await vi.waitFor(() =>
        expect(page.querySelectorAll('app-result-grid img')).toHaveLength(202),
      );
      expect(page.querySelector('.more')).toBeNull();
    });

    it('loads more of a new search while a part of the old one is still loading', async () => {
      const page = await open('/?q=forest', files(1, 200));
      reachEnd();
      const old = nextPart();
      await TestBed.inject(Router).navigateByUrl('/?q=beach');
      TestBed.tick();
      TestBed.inject(HttpTestingController)
        .expectOne((request) => request.url === '/api/search' && !request.params.has('offset'))
        .flush(files(1000, 200));
      await vi.waitFor(() =>
        expect(page.querySelector('img')?.getAttribute('src')).toContain('/1000/'),
      );

      reachEnd();
      const next = nextPart();
      expect(next.request.params.get('query')).toBe('beach');
      old.flush(files(201, 5));
      next.flush(files(1200, 1));

      await vi.waitFor(() =>
        expect(page.querySelectorAll('app-result-grid img')).toHaveLength(201),
      );
    });

    it('can try again when loading more failed', async () => {
      const page = await open('/', files(1, 200));
      reachEnd();
      nextPart().flush(null, { status: 500, statusText: 'Error' });
      await vi.waitFor(() => expect(page.querySelector('.more button')).not.toBeNull());

      page.querySelector<HTMLElement>('.more button')!.click();
      nextPart().flush(files(201, 1));

      await vi.waitFor(() =>
        expect(page.querySelectorAll('app-result-grid img')).toHaveLength(201),
      );
    });

    it('loads more while walking through the photos', async () => {
      const page = await open('/', files(1, 200));
      const tiles = page.querySelectorAll<HTMLElement>('app-result-grid button');
      tiles[199].click();
      nextPart().flush(files(201, 1));

      await vi.waitFor(() => expect(page.querySelector('dialog .next')).not.toBeNull());
    });
  });

  it('says so when nothing was found', async () => {
    const page = await open('/?q=forest', []);

    expect(page.querySelector('main')?.textContent).toContain('Nothing found');
  });
});
