export const thesesAddress = '/theses';
export const councilsAddress = '/thesis-councils';

/** Without an id the list is shown. */
export type ThesisView = { area: 'theses'; id: string | null } | { area: 'councils'; id: string | null };

const pattern = /^\/(theses|thesis-councils)(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function thesisAddress({ area, id }: ThesisView): string {
  const list = area === 'theses' ? thesesAddress : councilsAddress;
  return id === null ? list : `${list}/${id}`;
}

/** Null when the address is not about theses. */
export function readThesisAddress(pathname: string): ThesisView | null {
  const match = pattern.exec(pathname);
  if (match) return { area: match[1] === 'theses' ? 'theses' : 'councils', id: match[2] ?? null };
  if (pathname.startsWith(`${thesesAddress}/`)) return { area: 'theses', id: null };
  return pathname.startsWith(`${councilsAddress}/`) ? { area: 'councils', id: null } : null;
}
