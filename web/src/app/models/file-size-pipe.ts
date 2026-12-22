import { Pipe, PipeTransform } from '@angular/core';

@Pipe({ name: 'fileSize' })
export class FileSizePipe implements PipeTransform {
  transform(bytes: number): string {
    return bytes < 1e9
      ? `${Math.max(1, Math.round(bytes / 1e6))} MB`
      : `${(bytes / 1e9).toFixed(1)} GB`;
  }
}
