import { listPath } from '../../shared/list-query';
import type { BookingStatus, ReportStatus } from './labs-api';

export type RoomGroup = {
  inUse: '' | 'true' | 'false';
  broken: '' | 'true';
};

export type RoomsQuery = RoomGroup & {
  search: string;
  facultyId: string;
  page: number;
};

const everyRoomGroup: RoomGroup = { inUse: '', broken: '' };

export const emptyRoomsQuery: RoomsQuery = {
  search: '',
  facultyId: '',
  ...everyRoomGroup,
  page: 1,
};

export function roomsPath({ page, ...filters }: RoomsQuery): string {
  return listPath('/labs/rooms', filters, page);
}

export function toggleRoomGroup(query: RoomsQuery, group: Partial<RoomGroup>): RoomGroup {
  const next = { ...everyRoomGroup, ...group };
  return query.inUse === next.inUse && query.broken === next.broken ? everyRoomGroup : next;
}

export function roomOptionsListPath(facultyId?: string): string {
  return listPath('/labs/rooms', { facultyId }, 1, 100);
}

export type BookingGroup = {
  status: '' | BookingStatus;
  waiting: '' | 'true';
};

export type BookingsQuery = BookingGroup & {
  search: string;
  roomId: string;
  facultyId: string;
  departmentId: string;
  from: string;
  to: string;
  page: number;
};

const everyBookingGroup: BookingGroup = { status: '', waiting: '' };

export const emptyBookingsQuery: BookingsQuery = {
  search: '',
  roomId: '',
  facultyId: '',
  departmentId: '',
  from: '',
  to: '',
  ...everyBookingGroup,
  page: 1,
};

export function isInvalidDateRange({ from, to }: Pick<BookingsQuery, 'from' | 'to'>): boolean {
  return from !== '' && to !== '' && from > to;
}

export function bookingsPath(query: BookingsQuery): string | null {
  if (isInvalidDateRange(query)) return null;
  const { page, ...filters } = query;
  return listPath('/labs/bookings', filters, page);
}

export function toggleBookingGroup(query: BookingsQuery, group: Partial<BookingGroup>): BookingGroup {
  const next = { ...everyBookingGroup, ...group };
  return query.status === next.status && query.waiting === next.waiting ? everyBookingGroup : next;
}

export type ReportStatusFilter = '' | ReportStatus | 'OPEN';

export type ReportsQuery = {
  search: string;
  status: ReportStatusFilter;
  facultyId: string;
  page: number;
};

export const emptyReportsQuery: ReportsQuery = {
  search: '',
  status: '',
  facultyId: '',
  page: 1,
};

/** A message opens one report, without the filters of the list. */
export function reportsPath({ page, ...filters }: ReportsQuery, reportId: string | null = null): string {
  if (reportId !== null) return `/labs/reports?id=${reportId}`;
  return listPath('/labs/reports', filters, page);
}
