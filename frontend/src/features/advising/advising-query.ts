import type { AdvisingEntryKind } from './advising-words';
import { exportPath, hasActiveFilters, listPath } from '../../shared/list-query';
import type { StudyStatus } from '../../shared/student-status';

export type ClassesQuery = {
  search: string;
  semesterId: string;
  facultyId: string;
  withoutAdviser: '' | 'true' | 'false';
  warned: '' | 'true';
  page: number;
};

export const emptyClassesQuery: ClassesQuery = {
  search: '',
  semesterId: '',
  facultyId: '',
  withoutAdviser: '',
  warned: '',
  page: 1,
};

export function classesPath({ page, ...filters }: ClassesQuery): string {
  return listPath('/advising/classes', filters, page);
}

export function toggleClassesAdviser(query: ClassesQuery, value: 'true' | 'false'): '' | 'true' | 'false' {
  return query.withoutAdviser === value ? '' : value;
}

export function classDetailPath(classId: string, semesterId: string): string {
  const query = semesterId ? `?${new URLSearchParams({ semesterId })}` : '';
  return `/advising/classes/${classId}${query}`;
}

export type StudentStatusFilter = StudyStatus | 'ALL';

export type ResultsGroup = {
  warned: '' | 'true';
  failed: '' | 'true';
};

export type ResultsQuery = ResultsGroup & {
  search: string;
  semesterId: string;
  classId: string;
  status: StudentStatusFilter;
  page: number;
};

const everyResultsGroup: ResultsGroup = { warned: '', failed: '' };

export const emptyResultsQuery: ResultsQuery = {
  search: '',
  semesterId: '',
  classId: '',
  status: 'STUDYING',
  ...everyResultsGroup,
  page: 1,
};

/** The list starts with who is studying, so that choice is not a filter. */
export function hasActiveResultsFilters({ status, ...query }: ResultsQuery): boolean {
  return status !== emptyResultsQuery.status || hasActiveFilters(query);
}

export function resultsPath({ page, ...filters }: ResultsQuery): string {
  return listPath('/advising/students', filters, page);
}

export function toggleResultsGroup(query: ResultsQuery, group: Partial<ResultsGroup>): ResultsGroup {
  const next = { ...everyResultsGroup, ...group };
  return query.warned === next.warned && query.failed === next.failed ? everyResultsGroup : next;
}

export function classStudentsResultsPath(classId: string, semesterId: string, page: number): string {
  return listPath('/advising/students', { classId, semesterId }, page);
}

export type ScholarshipsQuery = {
  search: string;
  semesterId: string;
  classId: string;
  cohort: string;
  rank: string;
  page: number;
};

export const emptyScholarshipsQuery: ScholarshipsQuery = {
  search: '',
  semesterId: '',
  classId: '',
  cohort: '',
  rank: '',
  page: 1,
};

export function scholarshipsPath({ page, ...filters }: ScholarshipsQuery): string {
  return listPath('/advising/scholarships', filters, page);
}

export type GradesQuery = {
  search: string;
  semesterId: string;
  departmentId: string;
  highFailure: '' | 'true';
  page: number;
};

export const emptyGradesQuery: GradesQuery = {
  search: '',
  semesterId: '',
  departmentId: '',
  highFailure: '',
  page: 1,
};

export function gradesPath({ page, ...filters }: GradesQuery): string {
  return listPath('/advising/grades', filters, page);
}

export function toggleGradesHighFailure(query: GradesQuery): '' | 'true' {
  return query.highFailure === 'true' ? '' : 'true';
}

export function courseGradesPath(courseId: string, semesterId: string | null): string {
  const query = semesterId ? `?${new URLSearchParams({ semesterId })}` : '';
  return `/advising/grades/${courseId}${query}`;
}

export type EntriesQuery = {
  search: string;
  classId: string;
  kind: '' | AdvisingEntryKind;
  facultyId: string;
  from: string;
  to: string;
  page: number;
};

export const emptyEntriesQuery: EntriesQuery = {
  search: '',
  classId: '',
  kind: '',
  facultyId: '',
  from: '',
  to: '',
  page: 1,
};

export function isInvalidDateRange({ from, to }: Pick<EntriesQuery, 'from' | 'to'>): boolean {
  return from !== '' && to !== '' && from > to;
}

export function entriesPath(query: EntriesQuery): string | null {
  if (isInvalidDateRange(query)) return null;
  const { page, ...filters } = query;
  return listPath('/advising/entries', filters, page);
}

export function entriesExportPath(query: EntriesQuery): string | null {
  if (isInvalidDateRange(query)) return null;
  const { page, ...filters } = query;
  return exportPath('/advising/entries/export', filters);
}

export function toggleEntriesKind(query: EntriesQuery, kind: AdvisingEntryKind): '' | AdvisingEntryKind {
  return query.kind === kind ? '' : kind;
}

export function classEntriesPath(classId: string, page: number): string {
  return listPath('/advising/entries', { classId }, page);
}

export function studentEntriesPath(studentId: string, page: number): string {
  return listPath('/advising/entries', { studentId }, page);
}
