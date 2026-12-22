import { DecimalPipe, formatNumber } from '@angular/common';
import { Component, LOCALE_ID, computed, inject } from '@angular/core';
import { ScanMonitor } from '../library/scan-monitor';

function count(amount: number, name: string): string {
  return amount === 0 ? '' : `${amount} ${name}${amount === 1 ? '' : 's'}`;
}

const MAX_NAMES = 10;

@Component({
  selector: 'app-scan-status',
  imports: [DecimalPipe],
  templateUrl: './scan-status.html',
  styleUrl: './scan-status.css',
})
export class ScanStatus {
  private readonly locale = inject(LOCALE_ID);
  protected readonly monitor = inject(ScanMonitor);

  // More than one analysis can skip the same file.
  private readonly skipped = computed(() => [
    ...new Set(this.monitor.status()?.lastResult?.skipped.map((file) => file.path)),
  ]);

  protected readonly summary = computed(() => {
    const result = this.monitor.status()?.lastResult;
    if (!result) {
      return '';
    }

    const files = formatNumber(result.analyzed + result.unchanged, this.locale);
    const unreadable = [
      count(this.skipped().length, 'file'),
      count(result.unreadableFolders.length, 'folder'),
    ].filter((part) => part);
    return unreadable.length > 0
      ? `${files} photos and videos. ${unreadable.join(' and ')} could not be read.`
      : `${files} photos and videos.`;
  });
  protected readonly hint = computed(() => {
    const names = this.skipped().slice(0, MAX_NAMES);
    const others = this.skipped().length - names.length;
    return ['Look for new files', this.summary(), ...names, others > 0 ? `and ${others} more` : '']
      .filter((line) => line)
      .join('\n');
  });

  constructor() {
    void this.monitor.watch();
  }
}
