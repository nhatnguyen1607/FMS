import { formatNumber } from '../../shared/format-number';
import {
  bookingStatusLabels,
  equipmentConditionLabels,
  reportStatusLabels,
  roomStateLabels,
} from '../../shared/lab-words';
import type { Page } from '../../shared/list-query';
import type { BadgeTone } from '../../shared/StatusBadge';

export const roomStates = {
  inUse: { label: roomStateLabels.inUse, tone: 'success' },
  stopped: { label: roomStateLabels.stopped, tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const equipmentConditions = {
  WORKING: { label: equipmentConditionLabels.WORKING, tone: 'success' },
  BROKEN: { label: equipmentConditionLabels.BROKEN, tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const bookingStatuses = {
  PENDING: { label: bookingStatusLabels.PENDING, tone: 'info' },
  APPROVED: { label: bookingStatusLabels.APPROVED, tone: 'success' },
  REJECTED: { label: bookingStatusLabels.REJECTED, tone: 'danger' },
  CANCELLED: { label: bookingStatusLabels.CANCELLED, tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const reportStatuses = {
  NEW: { label: reportStatusLabels.NEW, tone: 'warning' },
  IN_PROGRESS: { label: reportStatusLabels.IN_PROGRESS, tone: 'info' },
  DONE: { label: reportStatusLabels.DONE, tone: 'success' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const scheduleKinds = {
  CLASS: { label: 'Lớp học', tone: 'info' },
  BOOKING: { label: 'Đã đặt', tone: 'success' },
  WAITING: { label: 'Chờ duyệt', tone: 'warning' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type EquipmentCondition = keyof typeof equipmentConditions;
export type BookingStatus = keyof typeof bookingStatuses;
export type ReportStatus = keyof typeof reportStatuses;
export type ScheduleKind = keyof typeof scheduleKinds;

export type NamedRef = { id: string; name: string };
export type CodedRef = { id: string; code: string; name: string };
export type DepartmentOption = { id: string; name: string; facultyId: string };

export type RoomSummary = {
  id: string;
  code: string;
  name: string;
  capacity: number;
  inUse: boolean;
  faculty: NamedRef;
  equipmentCount: number;
  brokenCount: number;
  openReports: number;
};

export type RoomCounts = {
  inUse: number;
  stopped: number;
  broken: number;
};

export type RoomPage = Page<RoomSummary> & { counts: RoomCounts };

export type RoomOption = {
  id: string;
  code: string;
  name: string;
  capacity: number;
};

export type EquipmentItem = {
  id: string;
  code: string;
  name: string;
  quantity: number;
  condition: EquipmentCondition;
  openReports: number;
  version: string;
};

export type RoomActions = {
  canManage: boolean;
  canBook: boolean;
  canReport: boolean;
};

export type RoomDetail = RoomSummary & {
  version: string;
  equipment: EquipmentItem[];
  actions: RoomActions;
};

export type ScheduleEntry = {
  day: string;
  firstPeriod: number;
  lastPeriod: number;
  kind: ScheduleKind;
  title: string | null;
};

export type RoomSchedule = {
  from: string;
  to: string;
  entries: ScheduleEntry[];
};

export type BookingSummary = {
  id: string;
  room: CodedRef;
  usedOn: string;
  firstPeriod: number;
  lastPeriod: number;
  bookedBy: NamedRef;
  department: NamedRef | null;
  purpose: string;
  peopleCount: number;
  status: BookingStatus;
  createdAt: string;
  mayDecide: boolean;
};

export type BookingCounts = {
  pending: number;
  approved: number;
  rejected: number;
  cancelled: number;
  waiting: number;
};

export type BookingPage = Page<BookingSummary> & { counts: BookingCounts };

export type BookingActions = {
  canEdit: boolean;
  canCancel: boolean;
  canDecide: boolean;
};

export type BookingDetail = BookingSummary & {
  faculty: NamedRef;
  capacity: number;
  reviewedBy: string | null;
  reviewedAt: string | null;
  reviewNote: string | null;
  warnings: string[];
  version: string;
  actions: BookingActions;
};

export type BookingCreateResult = {
  id: string;
  warnings: string[];
};

export type BookingEditResult = {
  warnings: string[];
};

export type ReportEquipmentRef = CodedRef & { condition: EquipmentCondition };

export type ReportActions = {
  canStart: boolean;
  canFinish: boolean;
};

export type ReportItem = {
  id: string;
  equipment: ReportEquipmentRef;
  room: CodedRef;
  description: string;
  status: ReportStatus;
  reportedBy: NamedRef;
  handledBy: NamedRef | null;
  outcome: string | null;
  createdAt: string;
  version: string;
  actions: ReportActions;
};

export type ReportCounts = {
  new: number;
  inProgress: number;
  done: number;
};

export type ReportPage = Page<ReportItem> & { counts: ReportCounts };

export function describeEquipmentSummary(equipmentCount: number, brokenCount: number): string {
  if (equipmentCount === 0) return 'Chưa có';
  if (brokenCount > 0) return `${formatNumber(equipmentCount)} thiết bị (${formatNumber(brokenCount)} đang hỏng hoặc được báo hỏng)`;
  return `${formatNumber(equipmentCount)} thiết bị`;
}
