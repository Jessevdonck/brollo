import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import {
  Component,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  model,
  viewChild,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { contentUrl, showUrl, thumbnailUrl } from '../library/file-urls';
import { Description, FilePlace, Moment, SearchResult } from '../library/library.models';
import { DurationPipe } from '../shared/duration-pipe';
import { ViewerSettings } from './viewer-settings';

@Component({
  selector: 'app-viewer',
  imports: [DurationPipe],
  templateUrl: './viewer.html',
  styleUrl: './viewer.css',
})
export class Viewer {
  private readonly http = inject(HttpClient);
  protected readonly settings = inject(ViewerSettings);

  readonly results = input.required<SearchResult[]>();
  readonly index = model.required<number | null>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');

  protected readonly result = computed(() => this.results()[this.index() ?? 0]);
  protected readonly name = computed(() => this.result().path.split('/').at(-1));
  protected readonly content = computed(() => contentUrl(this.result().fileId));
  protected readonly start = computed(() => this.result().moments[0]?.timestamp ?? 0);

  private readonly descriptions = httpResource<Description[]>(() =>
    this.result().kind === 'Video' ? `/api/files/${this.result().fileId}/descriptions` : undefined,
  );

  private readonly placeResource = httpResource<FilePlace | null>(
    () => `/api/files/${this.result().fileId}/place`,
  );
  protected readonly place = computed(() =>
    this.placeResource.hasValue() ? this.placeResource.value() : null,
  );

  // Belongs to the part of the video that opens.
  protected readonly description = computed(() =>
    this.descriptions.hasValue()
      ? this.descriptions.value().findLast((part) => part.start <= this.start())?.text
      : undefined,
  );

  // Browsers cannot play every format. Starts over for every result.
  protected readonly unplayable = linkedSignal<SearchResult, boolean>({
    source: this.result,
    computation: () => false,
  });

  protected readonly folderProblem = linkedSignal<SearchResult, string>({
    source: this.result,
    computation: () => '',
  });

  protected readonly moments = computed(() =>
    this.result().moments.toSorted((a, b) => a.timestamp - b.timestamp),
  );

  constructor() {
    afterNextRender(() => {
      const dialog = this.dialog().nativeElement;
      dialog.showModal();
      // Otherwise a video gets the focus, and the arrow keys would not move to the next result.
      dialog.focus();
    });
  }

  protected still(at: number, size: 'Small' | 'Large'): string {
    return thumbnailUrl(this.result().fileId, at, size);
  }

  protected move(step: number): void {
    const next = (this.index() ?? 0) + step;
    if (next >= 0 && next < this.results().length) {
      this.index.set(next);
      // The button that has the focus can disappear, and then the arrow keys would stop working.
      this.dialog().nativeElement.focus();
    }
  }

  protected onKey(event: KeyboardEvent): void {
    // The arrow keys skip through a video while it has the focus.
    if (event.target instanceof HTMLVideoElement) {
      return;
    }

    if (event.key === 'ArrowLeft') {
      this.move(-1);
    } else if (event.key === 'ArrowRight') {
      this.move(1);
    }
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected async showInFolder(): Promise<void> {
    const result = this.result();
    this.folderProblem.set('');
    try {
      await firstValueFrom(this.http.post(showUrl(result.fileId), null));
    } catch (error) {
      if (this.result() === result) {
        this.folderProblem.set(this.explain(error));
      }
    }
  }

  private explain(error: unknown): string {
    switch (error instanceof HttpErrorResponse && error.status) {
      case 403:
        return 'The folder only opens on the computer that runs Brollo.';
      case 404:
        return 'This file is no longer in the folder.';
      default:
        return 'The folder could not be opened. Check that Brollo is running and try again.';
    }
  }

  protected jumpTo(moment: Moment): void {
    const video = this.video()?.nativeElement;
    if (video) {
      video.currentTime = moment.timestamp;
      void video.play();
    }
  }
}
