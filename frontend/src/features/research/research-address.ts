const outputsAddress = '/research-outputs';
const ownAddress = '/my-research';

/** Without an id the list is shown. */
export type ResearchView = { area: 'outputs'; id: string | null } | { area: 'my-research' };

const pattern = /^\/research-outputs(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function researchAddress(view: ResearchView): string {
  if (view.area === 'my-research') return ownAddress;
  return view.id === null ? outputsAddress : `${outputsAddress}/${view.id}`;
}

/** Null when the address is not about research. */
export function readResearchAddress(pathname: string): ResearchView | null {
  if (pathname === ownAddress || pathname === `${ownAddress}/`) return { area: 'my-research' };
  const match = pattern.exec(pathname);
  if (match) return { area: 'outputs', id: match[1] ?? null };
  return pathname.startsWith(`${outputsAddress}/`) ? { area: 'outputs', id: null } : null;
}
