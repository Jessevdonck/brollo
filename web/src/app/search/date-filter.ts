import { DatePipe } from '@angular/common';
import { Component, input, output, signal } from '@angular/core';
import { FilterMenu } from './filter-menu';
import { Period, toPeriod } from './period';

@Component({
  selector: 'app-date-filter',
  imports: [DatePipe, FilterMenu],
  templateUrl: './date-filter.html',
  styleUrl: './filter-panel.css',
})
export class DateFilter {
  readonly from = input('');
  readonly to = input('');
  readonly changed = output<Period>();

  protected readonly editing = signal(false);

  protected apply(event: Event, from: string, to: string): void {
    event.preventDefault();
    this.changed.emit(toPeriod(from, to));
  }

  protected clear(): void {
    this.changed.emit({ from: '', to: '' });
  }
}
