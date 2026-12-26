const requestsBase = '/requests';
const ownBase = '/my-requests';
const delegationsBase = '/delegations';

export type EOfficeView =
  | { area: 'requests'; id: string | null }
  | { area: 'my-requests' }
  | { area: 'delegations' };

const requestPattern = /^\/requests(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function eofficeAddress(view: EOfficeView): string {
  if (view.area === 'my-requests') return ownBase;
  if (view.area === 'delegations') return delegationsBase;
  return view.id === null ? requestsBase : `${requestsBase}/${view.id}`;
}

export function readEOfficeAddress(pathname: string): EOfficeView | null {
  if (pathname === ownBase || pathname === `${ownBase}/`) return { area: 'my-requests' };
  if (pathname === delegationsBase || pathname === `${delegationsBase}/`) return { area: 'delegations' };
  const match = requestPattern.exec(pathname);
  if (match) return { area: 'requests', id: match[1] ?? null };
  return pathname.startsWith(`${requestsBase}/`) ? { area: 'requests', id: null } : null;
}
