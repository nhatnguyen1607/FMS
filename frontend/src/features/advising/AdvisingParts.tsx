import type { CSSProperties } from 'react';
import { AppLink } from '../../shared/AppLink';
import type { AdvisingEntryKind } from './advising-words';
import { formatNumber } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { studyStatuses } from '../../shared/student-status';
import type { StudyStatus } from '../../shared/student-status';
import { advisingAddress } from './advising-address';
import type { AdvisingView } from './advising-address';
import {
  bucketPercentages,
  describeClassWarnings,
  describeWarningLevel,
  entryKinds,
  gradeBucketDescriptions,
  gradeBucketLabels,
  singleStudentGradeNotice,
} from './advising-api';
import type { ClassWarnings } from './advising-api';

export type OpenAdvisingView = (view: AdvisingView) => void;

export function ClassLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenAdvisingView }) {
  const view: AdvisingView = { area: 'student-classes', id };
  return <AppLink href={advisingAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function StudentLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenAdvisingView }) {
  const view: AdvisingView = { area: 'student-results', id };
  return <AppLink href={advisingAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function CourseGradeLink({ courseId, semesterId, children, onOpen }: {
  courseId: string;
  semesterId: string | null;
  children: string;
  onOpen: OpenAdvisingView;
}) {
  const view: AdvisingView = { area: 'grades', courseId, semesterId };
  return <AppLink href={advisingAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function EntryLink({ id, children, onOpen }: { id: string; children: string; onOpen: OpenAdvisingView }) {
  const view: AdvisingView = { area: 'advising-notes', id };
  return <AppLink href={advisingAddress(view)} className="record-link" onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function EntryKindBadge({ kind }: { kind: AdvisingEntryKind }) {
  const { label, tone } = entryKinds[kind];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function WarningLevelBadge({ level }: { level: number | null }) {
  const { text, tone } = describeWarningLevel(level);
  if (tone === 'muted') return <span className="workspace-muted">{text}</span>;
  if (level === 0) return <span className="workspace-muted">{text}</span>;
  return <StatusBadge tone={tone}>{text}</StatusBadge>;
}

export function ClassWarningsValue({ warnings, warningsMissing }: {
  warnings: ClassWarnings | null;
  warningsMissing: boolean;
}) {
  const { text, tone } = describeClassWarnings(warnings, warningsMissing);
  if (tone === 'muted') return <span className="workspace-muted">{text}</span>;
  return <StatusBadge tone={tone} className="workspace-tabular">{text}</StatusBadge>;
}

export function StudyStatusBadge({ status }: { status: StudyStatus }) {
  const { label, tone } = studyStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function HighFailureBadge({ highFailure }: { highFailure: boolean | null }) {
  if (!highFailure) return null;
  return <StatusBadge tone="danger">Trượt trên 30%</StatusBadge>;
}

export function GradeHistogram({ buckets, title, compact = false }: {
  buckets: number[] | null;
  title: string;
  compact?: boolean;
}) {
  if (buckets === null) return <p className="workspace-muted">{singleStudentGradeNotice}</p>;
  const percentages = bucketPercentages(buckets);

  return <div className={`advising-chart${compact ? ' is-compact' : ''}`}>
    <ul className="advising-bars" aria-hidden="true">
      {gradeBucketLabels.map((label, index) => {
        const count = buckets[index] ?? 0;
        const pct = percentages[index] ?? 0;
        const style = { '--bar-pct': `${pct}%` } as CSSProperties;
        return <li key={label} className="advising-bar-item">
          <span className="advising-bar-count workspace-tabular">{formatNumber(count)}</span>
          <span className="advising-bar-track">
            <span className="advising-bar-fill" style={style} />
          </span>
          <span className="advising-bar-label workspace-tabular">{label}</span>
        </li>;
      })}
    </ul>
    <table className="sr-only">
      <caption>Phổ điểm {title}</caption>
      <thead><tr><th scope="col">Khoảng điểm</th><th scope="col">Số sinh viên</th></tr></thead>
      <tbody>
        {gradeBucketDescriptions.map((description, index) => (
          <tr key={description}>
            <th scope="row">{description}</th>
            <td>{formatNumber(buckets[index] ?? 0)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  </div>;
}
