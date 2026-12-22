export interface Person {
  id: number;
  // Empty until someone gives a name.
  name: string | null;
  fileCount: number;
  coverFaceId: number;
}

export interface Face {
  id: number;
  path: string;
}

export interface PersonFaces {
  // Also counts the faces that are not in the list.
  total: number;
  faces: Face[];
}

export function faceUrl(faceId: number): string {
  return `/api/faces/${faceId}/thumbnail`;
}
