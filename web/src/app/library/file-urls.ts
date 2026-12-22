export type ThumbnailSize = 'Small' | 'Large';

// Without the version, browsers can still have the wrong file of an older Brollo under this address.
export function contentUrl(fileId: number): string {
  return `/api/files/${fileId}/content?v=2`;
}

export function showUrl(fileId: number): string {
  return `/api/files/${fileId}/show`;
}

export function thumbnailUrl(fileId: number, at = 0, size: ThumbnailSize = 'Small'): string {
  return `/api/files/${fileId}/thumbnail?at=${at}&size=${size}`;
}
