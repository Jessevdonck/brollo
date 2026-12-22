import { TestBed } from '@angular/core/testing';
import { PageConnection } from './page-connection';

class FakeSocket extends EventTarget {
  static readonly OPEN = 1;
  static all: FakeSocket[] = [];
  readonly readyState = FakeSocket.OPEN;
  readonly sent: string[] = [];
  closedWith: number | null = null;

  constructor(readonly url: string) {
    super();
    FakeSocket.all.push(this);
  }

  send(text: string): void {
    this.sent.push(text);
  }

  close(code: number): void {
    this.closedWith = code;
  }
}

describe('PageConnection', () => {
  beforeEach(() => {
    FakeSocket.all = [];
    vi.useFakeTimers();
    vi.stubGlobal('WebSocket', FakeSocket);
    TestBed.inject(PageConnection).start();
  });

  afterEach(() => {
    // The listeners on the window stay, so this ends the connection of this test.
    window.dispatchEvent(new Event('pagehide'));
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    vi.useRealTimers();
  });

  it('connects again when the connection is lost', () => {
    FakeSocket.all[0].dispatchEvent(new Event('close'));
    vi.advanceTimersByTime(2000);

    expect(FakeSocket.all.map((socket) => socket.url)).toEqual(['/api/page', '/api/page']);
  });

  it('tells whether the page is visible', () => {
    FakeSocket.all[0].dispatchEvent(new Event('open'));
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    document.dispatchEvent(new Event('visibilitychange'));

    expect(FakeSocket.all[0].sent).toEqual(['visible', 'hidden']);
  });

  it('says goodbye when the page closes and does not connect again', () => {
    window.dispatchEvent(new Event('pagehide'));
    FakeSocket.all[0].dispatchEvent(new Event('close'));
    vi.advanceTimersByTime(2000);

    expect(FakeSocket.all.map((socket) => socket.closedWith)).toEqual([1000]);
  });

  it('connects again when the back button shows the page', () => {
    window.dispatchEvent(new Event('pagehide'));
    const before = FakeSocket.all.length;

    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));

    expect(FakeSocket.all.length).toBeGreaterThan(before);
  });
});
