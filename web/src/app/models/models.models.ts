export interface ModelPart {
  id: string;
  title: string;
  description: string;
  // In bytes.
  size: number;
  downloaded: number;
  isRequired: boolean;
  isSuggested: boolean;
  isInstalled: boolean;
}

export interface Download {
  running: boolean;
  // In bytes. The total is 0 when Brollo has just started.
  done: number;
  total: number;
  error: string | null;
}

export interface Models {
  canSearch: boolean;
  parts: ModelPart[];
  download: Download;
}
