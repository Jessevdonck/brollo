export type ThumbnailSize = 'Small' | 'Large';

export function contentUrl(fileId: number): string {
  return `/api/files/${fileId}/content`;
}

export function showUrl(fileId: number): string {
  return `/api/files/${fileId}/show`;
}

export function thumbnailUrl(fileId: number, at = 0, size: ThumbnailSize = 'Small'): string {
  return `/api/files/${fileId}/thumbnail?at=${at}&size=${size}`;
}
