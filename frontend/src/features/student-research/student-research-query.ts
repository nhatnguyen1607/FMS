import { listPath } from '../../shared/list-query';
import type { ConferenceState, ProjectState } from '../../shared/student-research-words';

export type ProjectStateFilter = '' | ProjectState | 'WAITING' | 'FINISHED';

export type ProjectGroup = {
  state: ProjectStateFilter;
  overdue: '' | 'true';
};

export type ProjectsQuery = ProjectGroup & {
  search: string;
  academicYear: string;
  mine: '' | 'true';
  waiting: '' | 'true';
  facultyId: string;
  departmentId: string;
  page: number;
};

const everyProjectGroup: ProjectGroup = { state: '', overdue: '' };

export const emptyProjectsQuery: ProjectsQuery = {
  search: '',
  academicYear: '',
  mine: '',
  waiting: '',
  facultyId: '',
  departmentId: '',
  ...everyProjectGroup,
  page: 1,
};

export function projectsPath({ page, ...filters }: ProjectsQuery): string {
  return listPath('/student-projects', filters, page);
}

export function toggleProjectGroup(query: ProjectsQuery, group: Partial<ProjectGroup>): ProjectGroup {
  const next = { ...everyProjectGroup, ...group };
  return query.state === next.state && query.overdue === next.overdue ? everyProjectGroup : next;
}

export type ConferenceStateFilter = '' | ConferenceState | 'WAITING' | 'WITH_PROCEEDINGS';

export type ConferencesQuery = {
  search: string;
  state: ConferenceStateFilter;
  waiting: '' | 'true';
  facultyId: string;
  from: string;
  to: string;
  page: number;
};

export const emptyConferencesQuery: ConferencesQuery = {
  search: '',
  state: '',
  waiting: '',
  facultyId: '',
  from: '',
  to: '',
  page: 1,
};

export function isInvalidDateRange({ from, to }: Pick<ConferencesQuery, 'from' | 'to'>): boolean {
  return from !== '' && to !== '' && from > to;
}

export function conferencesPath(query: ConferencesQuery): string | null {
  if (isInvalidDateRange(query)) return null;
  const { page, ...filters } = query;
  return listPath('/conferences', filters, page);
}

export function toggleConferenceState(query: ConferencesQuery, state: Exclude<ConferenceStateFilter, ''>): ConferenceStateFilter {
  return query.state === state ? '' : state;
}
