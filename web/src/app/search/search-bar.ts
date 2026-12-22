import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-search-bar',
  templateUrl: './search-bar.html',
  styleUrl: './search-bar.css',
})
export class SearchBar {
  readonly query = input('');
  readonly searched = output<string>();

  protected submit(event: Event, text: string): void {
    event.preventDefault();
    this.searched.emit(text.trim());
  }
}
