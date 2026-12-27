import type { ReactNode } from 'react';
import { AppLink } from '../../shared/AppLink';
import { StatusBadge } from '../../shared/StatusBadge';
import { labsAddress } from './labs-address';
import type { LabsView } from './labs-address';
import {
  bookingStatuses,
  equipmentConditions,
  reportStatuses,
  roomStates,
  scheduleKinds,
} from './labs-api';
import type { BookingStatus, EquipmentCondition, ReportStatus, ScheduleKind } from './labs-api';

export type OpenView = (view: LabsView) => void;

export function RoomStateBadge({ inUse }: { inUse: boolean }) {
  const { label, tone } = inUse ? roomStates.inUse : roomStates.stopped;
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

/** Equipment that somebody reported is not shown as working before the report is done. */
export function EquipmentConditionBadge({ condition, openReports = 0 }: { condition: EquipmentCondition; openReports?: number }) {
  if (condition === 'WORKING' && openReports > 0) return <StatusBadge tone="warning">Đang được báo hỏng</StatusBadge>;
  const { label, tone } = equipmentConditions[condition];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function BookingStatusBadge({ status }: { status: BookingStatus }) {
  const { label, tone } = bookingStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function ReportStatusBadge({ status }: { status: ReportStatus }) {
  const { label, tone } = reportStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function ScheduleKindBadge({ kind }: { kind: ScheduleKind }) {
  const { label, tone } = scheduleKinds[kind];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function RoomLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenView }) {
  const view: LabsView = { area: 'labs', id };
  return <AppLink href={labsAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function BookingLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenView }) {
  const view: LabsView = { area: 'lab-bookings', id };
  return <AppLink href={labsAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function BookingWarnings({ title = 'Cảnh báo lịch đặt', warnings, footer }: {
  title?: string;
  warnings: readonly string[];
  footer?: ReactNode;
}) {
  if (warnings.length === 0) return null;
  return <div className="workspace-notice tone-warning lab-warnings" role="note">
    <strong>{title}</strong>
    <ul>{warnings.map(warning => <li key={warning}>{warning}</li>)}</ul>
    {footer}
  </div>;
}
