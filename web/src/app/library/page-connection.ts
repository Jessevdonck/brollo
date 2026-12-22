import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';

const RETRY_INTERVAL = 2000;
const NORMAL_CLOSURE = 1000;

// Brollo can stop by itself when no page is connected any more.
@Injectable({ providedIn: 'root' })
export class PageConnection {
  private readonly document = inject(DOCUMENT);
  private readonly window = this.document.defaultView!;
  private socket: WebSocket | null = null;

  start(): void {
    this.window.addEventListener('pagehide', () => this.leave());
    this.document.addEventListener('visibilitychange', () => this.sendVisibility());
    this.window.addEventListener('pageshow', (event) => {
      // The back button can show the old page again without loading it.
      if (event.persisted) {
        this.connect();
      }
    });
    this.connect();
  }

  private connect(): void {
    const socket = new WebSocket('/api/page');
    this.socket = socket;
    socket.addEventListener('open', () => this.sendVisibility());
    socket.addEventListener('close', () =>
      setTimeout(() => {
        if (this.socket === socket) {
          this.connect();
        }
      }, RETRY_INTERVAL),
    );
  }

  // Browsers can clear a tab that was hidden for long, which looks the same as closing the browser.
  private sendVisibility(): void {
    if (this.socket?.readyState === WebSocket.OPEN) {
      this.socket.send(this.document.visibilityState);
    }
  }

  private leave(): void {
    const socket = this.socket;
    this.socket = null;
    socket?.close(NORMAL_CLOSURE);
  }
}
