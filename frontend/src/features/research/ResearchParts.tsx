import { AppLink } from '../../shared/AppLink';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { outputStatuses } from './research-api';
import type { OutputStatus } from './research-api';
import { researchAddress } from './research-address';
import type { ResearchView } from './research-address';

export type OpenView = (view: ResearchView) => void;

export function OutputStatusBadge({ status }: { status: OutputStatus }) {
  const { label, tone } = outputStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function OutputLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenView }) {
  const view: ResearchView = { area: 'outputs', id };
  return <AppLink href={researchAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function Hours({ value }: { value: number | null }) {
  return value === null ? <span className="workspace-muted">{notConfigured}</span> : <>{formatNumber(value)}</>;
}
