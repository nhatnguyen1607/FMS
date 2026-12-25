import { AppLink } from '../../shared/AppLink';
import { StatusBadge } from '../../shared/StatusBadge';
import { curriculumAddress } from './curriculum-address';
import type { CurriculumView } from './curriculum-address';
import { syllabusStatuses } from './curriculum-api';
import type { SyllabusStatus } from './curriculum-api';

export type OpenView = (view: CurriculumView) => void;

export function RecordLink({ view, children, onOpen }: { view: CurriculumView; children: string; onOpen: OpenView }) {
  return <AppLink href={curriculumAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function SyllabusStatusBadge({ status }: { status: SyllabusStatus }) {
  const { label, tone } = syllabusStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

/** Outcomes of a programme with what they say, so a code in the matrix can be looked up. */
export function OutcomeList({ outcomes }: { outcomes: readonly { id?: string; code: string; content: string; isCurrent?: boolean }[] }) {
  return <dl className="outcome-list">
    {outcomes.map(({ id, code, content, isCurrent }) => <div key={id ?? code}>
      <dt>{code}</dt>
      <dd>{content}{isCurrent === false && <span className="outcome-old">Không còn áp dụng</span>}</dd>
    </div>)}
  </dl>;
}
