import { nameWithCode } from '../../shared/names';
import { roleLabels } from '../../shared/roles';
import { academicYearName, semesterName } from '../../shared/semesters';
import type { PendingKey } from './dashboard-access';
import { pendingSpecs } from './dashboard-sources';
import type { DashboardData } from './use-dashboard-data';

type RowContent = { id: string; title: string; sender: string; waitingSince: string | null; overdue?: boolean };
type Waiting = { total: number; rows: RowContent[] };
export type PendingRow = Required<RowContent> & { kind: PendingKey; key: string; href: string };

function waitingIn<Item>(page: { total: number; items: Item[] } | null, describe: (item: Item) => RowContent): Waiting {
  return page ? { total: page.total, rows: page.items.map(describe) } : { total: 0, rows: [] };
}

const readers: Record<PendingKey, (pending: DashboardData['pending']) => Waiting> = {
  requests: ({ requests }) => waitingIn(requests.data, ({ id, title, author, current, cancelRequestedAt }) =>
    ({ id, title: current ? title : `Xin hủy: ${title}`, sender: author.name, waitingSince: current?.receivedAt ?? cancelRequestedAt, overdue: current?.overdue })),
  plans: ({ plans }) => waitingIn(plans.data, ({ plan }) =>
    ({ id: plan.id, title: `${plan.departmentName} · ${semesterName(plan.semesterCode)}`, sender: plan.submitterName ?? '—', waitingSince: plan.submittedAt, overdue: plan.overdue })),
  councils: ({ councils }) => waitingIn(councils.data, ({ id, name, departmentName, submittedAt, overdue }) =>
    ({ id, title: name, sender: departmentName, waitingSince: submittedAt, overdue })),
  syllabuses: ({ syllabuses }) => waitingIn(syllabuses.data, ({ id, name, code, departmentName, waitingSince }) =>
    ({ id, title: nameWithCode(name, code), sender: departmentName, waitingSince })),
  outputs: ({ outputs }) => waitingIn(outputs.data, ({ id, content, declaredBy, waitingSince }) =>
    ({ id, title: content.title, sender: declaredBy.name, waitingSince })),
  'student-projects': pending => waitingIn(pending['student-projects'].data, ({ id, title, supervisor, waitingSince }) =>
    ({ id, title, sender: supervisor.name, waitingSince })),
  conferences: ({ conferences }) => waitingIn(conferences.data, ({ id, name, faculty, waitingSince }) =>
    ({ id, title: name, sender: faculty.name, waitingSince })),
  'lab-bookings': pending => waitingIn(pending['lab-bookings'].data, ({ id, room, bookedBy, createdAt }) =>
    ({ id, title: nameWithCode(room.name, room.code), sender: bookedBy.name, waitingSince: createdAt })),
  'faculty-rules': pending => {
    const sheet = pending['faculty-rules'].data;
    return sheet?.canApprove
      ? { total: 1, rows: [{ id: '', title: `Năm học ${academicYearName(sheet.academicYear)}`, sender: roleLabels.Secretary, waitingSince: sheet.version }] }
      : { total: 0, rows: [] };
  },
};

export function pendingTotal(kind: PendingKey, pending: DashboardData['pending']): number {
  return readers[kind](pending).total;
}

/** The records that wait for the person, the longest waiting first. */
export function pendingRows(kinds: readonly PendingKey[], pending: DashboardData['pending'], limit: number): PendingRow[] {
  return sortByWaiting(kinds.flatMap(kind => readers[kind](pending).rows.map(row =>
    ({ ...row, overdue: row.overdue ?? false, kind, key: `${kind}:${row.id}`, href: pendingSpecs[kind].openRecordHref(row.id) })))).slice(0, limit);
}

/** Records without a time come last. */
export function sortByWaiting<Row extends { waitingSince: string | null }>(rows: readonly Row[]): Row[] {
  const time = ({ waitingSince }: Row) => waitingSince === null ? Infinity : Date.parse(waitingSince);
  return [...rows].sort((a, b) => time(a) === time(b) ? 0 : time(a) - time(b));
}
