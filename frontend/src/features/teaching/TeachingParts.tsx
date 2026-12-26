import { formatNumber, notConfigured } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { describePeriods, weekdayName } from '../../shared/timetable';
import { planStatuses } from './teaching-api';
import type { ClassSession, PlanStatus, PlanTotals } from './teaching-api';

export function PlanStatusBadge({ status }: { status: PlanStatus }) {
  const { label, tone } = planStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function Hours({ value }: { value: number | null }) {
  return value === null ? <span className="workspace-muted">{notConfigured}</span> : <>{formatNumber(value)}</>;
}

/** Only assigned classes count, so a plan without any has no hours yet rather than 0. */
export function PlanHours({ totals: { lecturers, hours } }: { totals: PlanTotals }) {
  return lecturers === 0 ? <span className="workspace-muted">—</span> : <Hours value={hours} />;
}

export function SessionList({ sessions }: { sessions: ClassSession[] }) {
  return <ul className="session-list">
    {sessions.map(session => <li key={`${session.weekday}-${session.firstPeriod}`}>
      <strong>{weekdayName(session.weekday)}</strong>, {describePeriods(session)}, <span className="session-room">phòng {session.room}</span>
    </li>)}
  </ul>;
}
