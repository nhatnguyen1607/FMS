import { AppLink } from '../../shared/AppLink';
import { StatusBadge } from '../../shared/StatusBadge';
import { eofficeAddress } from './eoffice-address';
import type { EOfficeView } from './eoffice-address';
import { cancelWaitingLabel, delegationStates, overdueLabel, requestStatuses } from './eoffice-api';
import type { DelegationState, RequestStatus } from './eoffice-api';

export type OpenView = (view: EOfficeView) => void;

export function RequestStatusBadge({ status }: { status: RequestStatus }) {
  const { label, tone } = requestStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function OverdueBadge() {
  return <StatusBadge tone="danger">{overdueLabel}</StatusBadge>;
}

export function CancelWaitingBadge() {
  return <StatusBadge tone="warning">{cancelWaitingLabel}</StatusBadge>;
}

export function DelegationStateBadge({ state }: { state: DelegationState }) {
  const { label, tone } = delegationStates[state];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function RequestLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenView }) {
  const view: EOfficeView = { area: 'requests', id };
  return <AppLink href={eofficeAddress(view)} className="record-link workspace-tabular" onFollow={() => onOpen(view)}>{children}</AppLink>;
}
