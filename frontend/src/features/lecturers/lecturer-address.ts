export const lecturersAddress = '/lecturers';

const pattern = /^\/lecturers(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}))?\/?$/i;

export function lecturerAddress(lecturerId: string | null): string {
  return lecturerId === null ? lecturersAddress : `${lecturersAddress}/${lecturerId}`;
}

/** Null when the address is not about lecturers. A `lecturerId` of null means the list. */
export function readLecturerAddress(pathname: string): { lecturerId: string | null } | null {
  const match = pattern.exec(pathname);
  if (match) return { lecturerId: match[1] ?? null };
  return pathname.startsWith(`${lecturersAddress}/`) ? { lecturerId: null } : null;
}
