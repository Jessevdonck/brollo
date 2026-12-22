import { SearchResult } from './library.models';

export type ThumbnailSize = 'Small' | 'Large';

// A changed video needs another address, because Chrome can play the old one without asking.
export function contentUrl({ fileId, version }: SearchResult): string {
  return `/api/files/${fileId}/content?v=${version ?? ''}`;
}

export function showUrl(fileId: number): string {
  return `/api/files/${fileId}/show`;
}

export function thumbnailUrl(fileId: number, at = 0, size: ThumbnailSize = 'Small'): string {
  return `/api/files/${fileId}/thumbnail?at=${at}&size=${size}`;
}
