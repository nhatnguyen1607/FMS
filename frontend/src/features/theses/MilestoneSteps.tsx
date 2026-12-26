import type { ReactNode } from 'react';
import { fileAddress } from '../../shared/api';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { formatDay, formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { milestoneNames } from './theses-api';
import type { Milestone, ThesisDetail } from './theses-api';
import type { ThesisStep } from './ThesisDialogs';

const actors = ['Giảng viên hướng dẫn duyệt', 'Giảng viên hướng dẫn nộp tệp PDF', 'Giáo vụ Khoa nhập tỷ lệ', 'Thư ký hội đồng nhập điểm'];

/** The four milestones side by side. What can be done now stands at the milestone it belongs to. */
export function MilestoneSteps({ detail, busy, onStep }: { detail: ThesisDetail; busy: boolean; onStep: (step: ThesisStep) => void }) {
  const { thesis, milestones, can, scores } = detail;
  const button = (step: ThesisStep, label: string, main: boolean) =>
    <button className={`workspace-button${main ? ' workspace-primary' : ''}`} type="button" disabled={busy} onClick={() => onStep(step)}>{label}</button>;
  const isCurrent = (step: number) => thesis.status === 'IN_PROGRESS' && thesis.step === step;
  const markOf = ({ step, completedAt }: Milestone) =>
    completedAt ? 'is-done' : isCurrent(step) ? 'is-current' : thesis.status === 'FAILED' && thesis.step === step ? 'is-stopped' : '';
  const mustCorrect = thesis.belowDefenceStandard && thesis.step === 3;

  const details: Record<number, ReactNode> = {
    1: can.approveOutline && button('outline', 'Duyệt đề cương', true),
    2: <>
      {milestones[1].fileName && <a className="file-link" href={fileAddress(`/theses/${thesis.id}/draft`)}><Icon name="book" size={17} />{milestones[1].fileName}</a>}
      {can.submitDraft && button('draft', milestones[1].fileName ? 'Nộp bản thảo khác' : 'Nộp bản thảo', isCurrent(2) || mustCorrect)}
    </>,
    3: <>
      {thesis.plagiarismRate !== null && <p>Tỷ lệ trùng lặp <strong>{formatNumber(thesis.plagiarismRate)}%</strong></p>}
      {thesis.belowDefenceStandard && <StatusBadge tone="danger" className="is-long">Không đạt điều kiện bảo vệ</StatusBadge>}
      {mustCorrect && <p className="workspace-hint">Tỷ lệ phải từ 20% trở xuống. Cần nộp bản thảo đã sửa để kiểm tra lại.</p>}
      {can.checkPlagiarism && button('plagiarism', thesis.plagiarismRate === null ? 'Nhập tỷ lệ' : 'Sửa tỷ lệ', isCurrent(3) && !mustCorrect)}
    </>,
    4: can.enterScores && button('scores', scores.council === null ? 'Nhập điểm' : 'Sửa điểm', isCurrent(4)),
  };

  return <section className="workspace-panel milestone-panel" aria-label="Tiến độ bốn mốc">
    <ol className="milestone-steps">
      {milestones.map(milestone => <li key={milestone.step} aria-current={isCurrent(milestone.step) ? 'step' : undefined}
        className={markOf(milestone)}>
        <span className="milestone-mark">{milestone.completedAt ? <Icon name="check" size={18} /> : milestone.step}</span>
        <div className="milestone-body">
          <h2>{milestoneNames[milestone.step - 1]}</h2>
          <MilestoneState milestone={milestone} current={isCurrent(milestone.step)} />
          {details[milestone.step]}
        </div>
      </li>)}
    </ol>
  </section>;
}

function MilestoneState({ milestone: { step, dueOn, completedAt, completedBy, late }, current }: { milestone: Milestone; current: boolean }) {
  return <>
    <p className="milestone-due">Hạn {formatDay(dueOn)}{late && <StatusBadge tone="warning">{completedAt ? 'Hoàn thành trễ' : 'Trễ hạn'}</StatusBadge>}</p>
    {completedAt
      ? <p className="workspace-muted">{completedBy}, {formatTime(completedAt)}</p>
      : <p className="workspace-muted">{current ? `Đang chờ: ${actors[step - 1]}` : actors[step - 1]}</p>}
  </>;
}
