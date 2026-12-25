import { StatusStrip } from '../../shared/StatusStrip';
import type { ThesisCounts } from './theses-api';
import { toggleGroup } from './theses-query';
import type { ThesesQuery, ThesisGroup } from './theses-query';

const steps = ['Chờ duyệt đề cương', 'Chờ bản thảo', 'Chờ kiểm tra đạo văn', 'Chờ bảo vệ', 'Đã có điểm bảo vệ'];

export function MilestoneStrip({ counts, query, onChoose }: { counts: ThesisCounts; query: ThesesQuery; onChoose: (group: ThesisGroup) => void }) {
  const amounts = [...counts.steps, counts.defended];
  return <StatusStrip label="Số khóa luận theo mốc"
    stations={[
      ...steps.map((label, index) => {
        const step = String(index + 1);
        return { key: step, label, amount: amounts[index], pressed: query.step === step, onChoose: () => onChoose(toggleGroup(query, { step })) };
      }),
      { key: 'passed', label: 'Đạt', amount: counts.passed, pressed: query.status === 'PASSED', onChoose: () => onChoose(toggleGroup(query, { status: 'PASSED' })) },
    ]}
    alerts={[
      { key: 'late', icon: 'alert', tone: 'warning', label: 'Trễ hạn', amount: counts.late, pressed: query.late === 'true', onChoose: () => onChoose(toggleGroup(query, { late: 'true' })) },
      { key: 'failed', icon: 'cross', tone: 'danger', label: 'Không đạt', amount: counts.failed, pressed: query.status === 'FAILED', onChoose: () => onChoose(toggleGroup(query, { status: 'FAILED' })) },
    ]} />;
}
