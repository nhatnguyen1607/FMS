import { exportPath, listPath } from '../../shared/list-query';
import type { ReviewStatus } from '../../shared/review-statuses';
import type { ThesisStatus } from './theses-api';

/** A null semester means that the person has not chosen one yet, so the current semester is shown. */
type Term = { semesterId: string | null };
type Place = { facultyId: string; departmentId: string; page: number };

/** Milestone, result and delay exclude each other: the strip above the list shows one group at a time. */
export type ThesisGroup = { step: string; status: '' | ThesisStatus; late: '' | 'true' };
export type ThesesQuery = Term & Place & ThesisGroup & { search: string };
export type CouncilsQuery = Term & Place & { status: '' | ReviewStatus; overdue: '' | 'true' };

export const everyGroup: ThesisGroup = { step: '', status: '', late: '' };
export const emptyThesesQuery: ThesesQuery = { search: '', semesterId: null, facultyId: '', departmentId: '', ...everyGroup, page: 1 };
export const emptyCouncilsQuery: CouncilsQuery = { semesterId: null, facultyId: '', departmentId: '', status: '', overdue: '', page: 1 };

function withTerm<Query extends Term & { page: number }>(path: string, { page, semesterId, ...filters }: Query, currentSemesterId?: string): string {
  return listPath(path, { semesterId: semesterId ?? currentSemesterId, ...filters }, page);
}

export const thesesPath = (query: ThesesQuery, currentSemesterId?: string) => withTerm('/theses', query, currentSemesterId);
export const thesesExportPath = ({ page, semesterId, ...filters }: ThesesQuery, currentSemesterId?: string) =>
  exportPath('/theses/export', { semesterId: semesterId ?? currentSemesterId, ...filters });
export const councilsPath = (query: CouncilsQuery, currentSemesterId?: string) => withTerm('/thesis-councils', query, currentSemesterId);

export function hasFilters({ page, semesterId, ...filters }: ThesesQuery | CouncilsQuery): boolean {
  return semesterId !== null || Object.values(filters).some(value => value !== '');
}

/** One chosen semester alone hides nothing of that semester, so an empty list can still say what to do next. */
export function hidesPartOfSemester({ semesterId, ...query }: ThesesQuery | CouncilsQuery): boolean {
  return semesterId === '' || hasFilters({ ...query, semesterId: null } as ThesesQuery | CouncilsQuery);
}

/** Choosing the shown group again shows every thesis. */
export function toggleGroup(query: ThesesQuery, group: Partial<ThesisGroup>): ThesisGroup {
  const next = { ...everyGroup, ...group };
  return query.step === next.step && query.status === next.status && query.late === next.late ? everyGroup : next;
}
