import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import type { IconName } from '../../shared/Icons';
import type { ThesisCounts } from './theses-api';
import { toggleGroup } from './theses-query';
import type { ThesesQuery, ThesisGroup } from './theses-query';

const steps = ['Chờ duyệt đề cương', 'Chờ bản thảo', 'Chờ kiểm tra đạo văn', 'Chờ bảo vệ', 'Đã có điểm bảo vệ'];

/** The way of all theses at a glance. Every part filters the list below. */
export function MilestoneStrip({ counts, query, onChoose }: { counts: ThesisCounts; query: ThesesQuery; onChoose: (group: ThesisGroup) => void }) {
  const amounts = [...counts.steps, counts.defended];
  return <section className="milestone-strip workspace-panel" aria-label="Số khóa luận theo mốc">
    <ol>
      {steps.map((label, index) => {
        const step = String(index + 1);
        return <li key={step}>
          <button type="button" aria-pressed={query.step === step} onClick={() => onChoose(toggleGroup(query, { step }))}>
            <strong>{formatNumber(amounts[index])}</strong><span>{label}</span>
          </button>
        </li>;
      })}
    </ol>
    <div className="milestone-alerts">
      <GroupButton icon="alert" tone="warning" label="Trễ hạn" amount={counts.late} pressed={query.late === 'true'} onClick={() => onChoose(toggleGroup(query, { late: 'true' }))} />
      <GroupButton icon="cross" tone="danger" label="Không đạt" amount={counts.failed} pressed={query.status === 'FAILED'} onClick={() => onChoose(toggleGroup(query, { status: 'FAILED' }))} />
    </div>
  </section>;
}

function GroupButton({ icon, tone, label, amount, pressed, onClick }: {
  icon: IconName; tone: 'warning' | 'danger'; label: string; amount: number; pressed: boolean; onClick: () => void;
}) {
  return <button type="button" className={amount > 0 ? `tone-${tone}` : ''} aria-pressed={pressed} onClick={onClick}>
    <Icon name={icon} size={18} /><span>{label}</span><strong>{formatNumber(amount)}</strong>
  </button>;
}
