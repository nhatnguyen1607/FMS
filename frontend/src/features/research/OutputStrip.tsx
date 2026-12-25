import { StatusStrip } from '../../shared/StatusStrip';
import { outputStatuses } from './research-api';
import type { OutputCounts, OutputStatus } from './research-api';

const stations = [['PENDING', 'pending'], ['VERIFIED', 'verified'], ['APPROVED', 'approved']] as const;

export function OutputStrip({ counts, status, onChoose }: { counts: OutputCounts; status: '' | OutputStatus; onChoose: (status: '' | OutputStatus) => void }) {
  const group = (id: OutputStatus, amount: number) => ({
    key: id, label: outputStatuses[id].label, amount, pressed: status === id, onChoose: () => onChoose(status === id ? '' : id),
  });
  return <StatusStrip label="Số công trình theo trạng thái"
    stations={stations.map(([id, count]) => group(id, counts[count]))}
    alerts={[{ ...group('REJECTED', counts.rejected), icon: 'alert', tone: 'danger' }]} />;
}
