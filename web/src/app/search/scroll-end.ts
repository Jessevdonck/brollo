import { Directive, ElementRef, effect, inject, input, output } from '@angular/core';

// How far below the window the end can be, in pixels. Loading then starts before someone gets there.
const MARGIN = 1200;

// Tells when the end of a list is almost in view, and again when it still is after the list became longer.
@Directive({ selector: '[appScrollEnd]' })
export class ScrollEnd {
  readonly length = input.required<number>({ alias: 'appScrollEnd' });
  readonly reached = output<void>();

  constructor() {
    const element: HTMLElement = inject(ElementRef).nativeElement;
    effect((onCleanup) => {
      this.length();
      const observer = new IntersectionObserver(
        (entries) => {
          if (entries.some((entry) => entry.isIntersecting)) {
            this.reached.emit();
          }
        },
        { rootMargin: `${MARGIN}px` },
      );
      observer.observe(element);
      onCleanup(() => observer.disconnect());
    });
  }
}
