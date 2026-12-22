import {
  Component,
  ElementRef,
  afterRenderEffect,
  inject,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';

// A button that opens a panel, which closes after a click next to it. What is inside the tag appears in its place in
// the template: "icon" and "label" in the button, and the rest below it. The label only shows while the filter is on.
@Component({
  selector: 'app-filter-menu',
  templateUrl: './filter-menu.html',
  styleUrl: './filter-menu.css',
  host: {
    '(document:click)': 'closeOutside($event)',
    '(keydown.escape)': 'close()',
    '(submit)': 'close()',
  },
})
export class FilterMenu {
  private readonly element: HTMLElement = inject(ElementRef).nativeElement;

  readonly name = input.required<string>();
  readonly active = input(false);
  readonly open = model(false);
  readonly cleared = output<void>();

  private readonly button = viewChild.required<ElementRef<HTMLElement>>('button');

  constructor() {
    afterRenderEffect(() => {
      if (this.open()) {
        this.element.querySelector('input')?.focus();
      }
    });
  }

  // The panel disappears, so the focus goes back to its button.
  close(): void {
    this.open.set(false);
    this.button().nativeElement.focus();
  }

  protected closeOutside(event: Event): void {
    // A click inside the panel can remove its own button, so look at the path of the event.
    if (!event.composedPath().includes(this.element)) {
      this.open.set(false);
    }
  }
}
