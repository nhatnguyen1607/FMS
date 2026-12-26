const roomsBase = '/labs';
const bookingsBase = '/lab-bookings';
const reportsBase = '/equipment-reports';

export type LabsView =
  | { area: 'labs'; id: string | null }
  | { area: 'lab-bookings'; id: string | null }
  | { area: 'equipment-reports'; id: string | null };

const roomPattern = /^\/labs(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const reportPattern = /^\/equipment-reports(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const bookingPattern = /^\/lab-bookings(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function labsAddress(view: LabsView): string {
  if (view.area === 'equipment-reports') return view.id === null ? reportsBase : `${reportsBase}/${view.id}`;
  if (view.area === 'lab-bookings') return view.id === null ? bookingsBase : `${bookingsBase}/${view.id}`;
  return view.id === null ? roomsBase : `${roomsBase}/${view.id}`;
}

export function readLabsAddress(pathname: string): LabsView | null {
  const reportMatch = reportPattern.exec(pathname);
  if (reportMatch) return { area: 'equipment-reports', id: reportMatch[1] ?? null };
  if (pathname.startsWith(`${reportsBase}/`)) return { area: 'equipment-reports', id: null };
  const roomMatch = roomPattern.exec(pathname);
  if (roomMatch) return { area: 'labs', id: roomMatch[1] ?? null };
  if (pathname.startsWith(`${roomsBase}/`)) return { area: 'labs', id: null };
  const bookingMatch = bookingPattern.exec(pathname);
  if (bookingMatch) return { area: 'lab-bookings', id: bookingMatch[1] ?? null };
  return pathname.startsWith(`${bookingsBase}/`) ? { area: 'lab-bookings', id: null } : null;
}
