import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SearchResult } from '../library/library.models';
import { Viewer } from './viewer';

const RESULTS: SearchResult[] = [
  { fileId: 1, path: 'trip/a.jpg', kind: 'Photo', moments: [], version: 'a1' },
  {
    fileId: 2,
    path: 'trip/b.mp4',
    kind: 'Video',
    moments: [
      { timestamp: 40, text: null },
      { timestamp: 10, text: null },
    ],
    version: 'b1',
  },
];

describe('Viewer', () => {
  beforeAll(() => {
    // jsdom does not have these.
    HTMLDialogElement.prototype.showModal ??= () => {};
    HTMLDialogElement.prototype.close ??= () => {};
  });

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  async function settle(fixture: ComponentFixture<Viewer>): Promise<void> {
    TestBed.tick();
    const requests = TestBed.inject(HttpTestingController).match('/api/files/2/descriptions');
    requests.forEach((request) =>
      request.flush([
        { start: 0, text: 'A dog runs.' },
        { start: 30, text: 'A dog swims.' },
        { start: 60, text: 'A dog sleeps.' },
      ]),
    );
    TestBed.inject(HttpTestingController)
      .match('/api/files/1/place')
      .forEach((request) => request.flush({ label: 'Ghent, Belgium', isEstimated: true }));
    TestBed.inject(HttpTestingController)
      .match('/api/files/2/place')
      .forEach((request) => request.flush(null));
    await fixture.whenStable();
  }

  async function open(index: number) {
    const fixture = TestBed.createComponent(Viewer);
    fixture.componentRef.setInput('results', RESULTS);
    fixture.componentRef.setInput('index', index);
    await settle(fixture);
    const element: HTMLElement = fixture.nativeElement;
    const press = async (key: string) => {
      element.querySelector('dialog')!.dispatchEvent(new KeyboardEvent('keydown', { key }));
      await settle(fixture);
    };
    return { fixture, element, press };
  }

  it('takes the focus itself, so the arrow keys work right away', async () => {
    const focus = vi.spyOn(HTMLElement.prototype, 'focus');

    const { element } = await open(1);

    expect(focus.mock.contexts).toEqual([element.querySelector('dialog')]);
    focus.mockRestore();
  });

  it('starts a video at its best moment and lists the moments in order', async () => {
    const { element } = await open(1);

    expect(element.querySelector('video')?.getAttribute('src')).toBe(
      '/api/files/2/content?v=b1#t=40',
    );
    const labels = [...element.querySelectorAll('li')].map((item) => item.textContent?.trim());
    expect(labels).toEqual(['0:10', '0:40']);
  });

  it('describes the part of the video that opens after a click, until the next click', async () => {
    const { element, press } = await open(1);
    const info = () => element.querySelector<HTMLElement>('.info');
    expect(element.querySelector('.description')).toBeNull();
    expect(element.querySelector('.preview')?.textContent).toBe('A dog swims.');

    info()!.click();
    await press('ArrowLeft');
    expect(info()).toBeNull();
    await press('ArrowRight');

    expect(element.querySelector('.description')?.textContent).toBe('A dog swims.');
    expect(element.querySelector('.preview')).toBeNull();
    info()!.click();
    await press('ArrowRight');
    expect(element.querySelector('.description')).toBeNull();
  });

  it('remembers that the description is shown', async () => {
    localStorage.setItem('show-description', 'true');

    const { element } = await open(1);

    expect(element.querySelector('.description')?.textContent).toBe('A dog swims.');
  });

  it('shows the file in its folder after a click on the name', async () => {
    const { fixture, element, press } = await open(0);
    const click = async (status: number) => {
      element.querySelector<HTMLElement>('.name')!.click();
      TestBed.inject(HttpTestingController)
        .expectOne({ method: 'POST', url: '/api/files/1/show' })
        .flush(null, { status, statusText: 'Answer' });
      await fixture.whenStable();
    };
    const problem = () => element.querySelector('[role=alert]')?.textContent;

    expect(element.querySelector('.name')?.textContent?.trim()).toBe('a.jpg');
    await click(404);
    expect(problem()).toContain('no longer');
    await click(204);
    expect(problem()).toBeUndefined();
    await click(403);
    expect(problem()).toContain('computer that runs Brollo');
    await press('ArrowRight');
    expect(problem()).toBeUndefined();
  });

  it('says that an estimated place can be wrong', async () => {
    const { element, press } = await open(0);

    expect(element.textContent).toContain('Probably Ghent, Belgium');
    await press('ArrowRight');
    expect(element.textContent).not.toContain('Ghent');
  });

  it('shows a picture when the browser cannot play the video', async () => {
    const { fixture, element } = await open(1);

    element.querySelector('video')!.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    expect(element.querySelector('video')).toBeNull();
    expect(element.textContent).toContain('cannot play');
  });

  it('moves with the arrow keys and stops at the ends', async () => {
    const { fixture, press } = await open(0);

    await press('ArrowLeft');
    expect(fixture.componentInstance.index()).toBe(0);
    await press('ArrowRight');
    await press('ArrowRight');
    expect(fixture.componentInstance.index()).toBe(1);
  });
});
