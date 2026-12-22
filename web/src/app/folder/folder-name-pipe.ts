import { Pipe, PipeTransform } from '@angular/core';

@Pipe({ name: 'folderName' })
export class FolderNamePipe implements PipeTransform {
  // A drive such as C:\ has no name, so that stays as it is.
  transform(path: string): string {
    return path.match(/[^\\/]+$/)?.[0] ?? path;
  }
}
