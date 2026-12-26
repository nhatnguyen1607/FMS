import { StatusStrip } from '../../shared/StatusStrip';
import { overdueLabel, requestStatuses } from './eoffice-api';
import type { RequestCounts, RequestStatus } from './eoffice-api';
import { toggleRequestGroup } from './eoffice-query';
import type { RequestGroup, RequestsQuery } from './eoffice-query';

const allStations: readonly [RequestStatus, keyof RequestCounts][] = [
  ['DRAFT', 'draft'],
  ['PENDING', 'pending'],
  ['APPROVED', 'approved'],
  ['REJECTED', 'rejected'],
];

export function RequestStrip({ counts, query, showDraft, mayDecide, onChoose }: {
  counts: RequestCounts;
  query: RequestsQuery;
  showDraft: boolean;
  mayDecide: boolean;
  onChoose: (group: RequestGroup) => void;
}) {
  const visibleStations = showDraft ? allStations : allStations.filter(([status]) => status !== 'DRAFT');
  const stations = visibleStations.map(([status, countKey]) => ({
    key: status,
    label: requestStatuses[status].label,
    amount: counts[countKey],
    pressed: query.status === status && query.waiting === '' && query.overdue === '',
    onChoose: () => onChoose(toggleRequestGroup(query, { status })),
  }));
  return <StatusStrip
    label="Số đơn từ theo trạng thái"
    stations={stations}
    alerts={[
      ...(mayDecide ? [{
        key: 'waiting',
        icon: 'clock',
        tone: 'warning',
        label: 'Chờ bạn duyệt',
        amount: counts.waiting,
        pressed: query.waiting === 'true',
        onChoose: () => onChoose(toggleRequestGroup(query, { waiting: 'true' })),
      } as const] : []),
      {
        key: 'overdue',
        icon: 'alert',
        tone: 'danger',
        label: overdueLabel,
        amount: counts.overdue,
        pressed: query.overdue === 'true',
        onChoose: () => onChoose(toggleRequestGroup(query, { overdue: 'true' })),
      },
    ]} />;
}
