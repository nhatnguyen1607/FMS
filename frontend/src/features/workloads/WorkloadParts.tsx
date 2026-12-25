import { describeMissing } from '../../shared/faculty-numbers';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { workloadStates } from './workloads-api';
import type { WorkloadState } from './workloads-api';

export function WorkloadStateBadge({ state }: { state: WorkloadState }) {
  const { label, tone } = workloadStates[state];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function Hours({ value }: { value: number | null }) {
  return value === null ? <span className="workspace-muted">{notConfigured}</span> : <>{formatNumber(value)}</>;
}

/** Overtime or missing hours: one of them is always zero. */
export function Balance({ overtime, missing }: { overtime: number | null; missing: number | null }) {
  if (overtime === null || missing === null) return <Hours value={null} />;
  if (missing > 0) return <strong className="hours-short">Thiếu {formatNumber(missing)}</strong>;
  return overtime > 0 ? <strong className="hours-over">Vượt {formatNumber(overtime)}</strong> : <>Vừa đủ</>;
}

export function MissingNumbers({ codes }: { codes: readonly string[] }) {
  return codes.length > 0 ? <span className="missing-numbers">Còn thiếu: {describeMissing(codes)}</span> : null;
}
