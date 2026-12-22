export interface Moment {
  // Seconds from the start of the video.
  timestamp: number;
  // What was said, when the words of the search were found in the speech.
  text: string | null;
}

export interface Description {
  // Seconds from the start of the video.
  start: number;
  text: string;
}

export type MediaKind = 'Photo' | 'Video';

export interface SearchResult {
  fileId: number;
  path: string;
  kind: MediaKind;
  moments: Moment[];
  // Changes together with the file.
  version: string | null;
}

export interface IndexingResult {
  analyzed: number;
  unchanged: number;
  removed: number;
  skipped: { path: string; reason: string }[];
  unreadableFolders: string[];
}

export interface IndexingStatus {
  running: boolean;
  // The extra analysis that is running. The files themselves are searchable by then.
  analysis: string | null;
  done: number;
  total: number;
  lastResult: IndexingResult | null;
  error: string | null;
}

export interface FilePlace {
  label: string;
  // From another photo of the same day.
  isEstimated: boolean;
}
