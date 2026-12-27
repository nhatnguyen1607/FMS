import { AppLink } from '../../shared/AppLink';
import { FieldProblem, isWrong } from '../../shared/form-problems';
import { formatNumber } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { milestoneNames, thesisStatuses } from './theses-api';
import type { LecturerChoices, ThesisStatus } from './theses-api';
import { thesisAddress } from './thesis-address';
import type { ThesisView } from './thesis-address';

export function ThesisStatusBadge({ status }: { status: ThesisStatus }) {
  const { label, tone } = thesisStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function RecordLink({ view, children, onOpen }: { view: ThesisView; children: string; onOpen: (view: ThesisView) => void }) {
  return <AppLink href={thesisAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

/** Four marks, one for each milestone. The words beside it say the same. */
export function MilestoneTrack({ step, stopped }: { step: number; stopped: boolean }) {
  return <span className={`milestone-track${stopped ? ' is-stopped' : ''}`} aria-hidden="true">
    {milestoneNames.map((name, index) => <span key={name} className={index + 1 < step ? 'is-done' : index + 1 === step ? 'is-current' : ''} />)}
  </span>;
}

export function PlagiarismRate({ rate, tooHigh }: { rate: number | null; tooHigh: boolean }) {
  if (rate === null) return <span className="workspace-muted">—</span>;
  return tooHigh ? <strong className="rate-too-high">{formatNumber(rate)}%</strong> : <>{formatNumber(rate)}%</>;
}

/** Shows how many theses each lecturer supervises, so the choice takes the load into account. */
export function LecturerSelect({ label, choices, value, exceptId, countsLoad = false, problem, onChange }: {
  label: string; choices: LecturerChoices; value: string; exceptId?: string; countsLoad?: boolean; problem?: string; onChange: (lecturerId: string) => void;
}) {
  const { limit, lecturers } = choices;
  const isFull = (supervising: number) => countsLoad && limit !== null && supervising >= limit;
  return <label>{label}
    <select value={value} aria-invalid={isWrong(problem)} onChange={event => onChange(event.target.value)}>
      <option value="">Chọn giảng viên</option>
      {lecturers.filter(({ id }) => id !== exceptId).map(({ id, name, departmentName, supervising }) =>
        <option value={id} key={id} disabled={id !== value && isFull(supervising)}>
          {name}{departmentName && `, ${departmentName}`}{countsLoad && ` (đang hướng dẫn ${supervising}${limit === null ? '' : `/${limit}`})`}
        </option>)}
    </select>
    <FieldProblem text={problem} />
  </label>;
}
