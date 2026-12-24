import type { Role } from '../../../shared/roles';
import type { AccountStatus, Department, Faculty } from './administration-api';

export const peoplePageSize = 20;
export const searchMaxLength = 100;

export type RoleFilter = '' | Role | 'unassigned';
export type PeopleFilterValues = {
  search: string;
  facultyId: string;
  departmentId: string;
  role: RoleFilter;
  status: '' | AccountStatus;
};
export type PeopleQuery = PeopleFilterValues & { page: number };

export const emptyPeopleQuery: PeopleQuery = {
  search: '',
  facultyId: '',
  departmentId: '',
  role: '',
  status: '',
  page: 1,
};

export function hasActiveFilters({ search, facultyId, departmentId, role, status }: PeopleFilterValues): boolean {
  return [search.trim(), facultyId, departmentId, role, status].some(value => value !== '');
}

/** Another filter gives another list, so it starts at page 1 again. */
export function changeFilters(query: PeopleQuery, changes: Partial<PeopleFilterValues>): PeopleQuery {
  return { ...query, ...changes, page: 1 };
}

/** A faculty or department can be deleted while the list still filters by it. Returns the same query when nothing is missing. */
export function dropDeletedPlaces(
  query: PeopleQuery, faculties: readonly Pick<Faculty, 'id'>[], departments: readonly Pick<Department, 'id'>[],
): PeopleQuery {
  const isKnown = (id: string, places: readonly { id: string }[]) => id === '' || places.some(place => place.id === id);
  if (!isKnown(query.facultyId, faculties)) return changeFilters(query, { facultyId: '', departmentId: '' });
  if (!isKnown(query.departmentId, departments)) return changeFilters(query, { departmentId: '' });
  return query;
}

export function peoplePath(query: Partial<PeopleQuery>, pageSize = peoplePageSize): string {
  const parameters = new URLSearchParams();
  const search = query.search?.trim();
  if (search) parameters.set('search', search);
  if (query.facultyId) parameters.set('facultyId', query.facultyId);
  if (query.departmentId) parameters.set('departmentId', query.departmentId);
  if (query.role) parameters.set('role', query.role);
  if (query.status) parameters.set('status', query.status);
  parameters.set('page', String(query.page ?? 1));
  parameters.set('pageSize', String(pageSize));
  return `/users?${parameters}`;
}

export function countPages(total: number, pageSize = peoplePageSize): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

export function pageRange(page: number, itemCount: number, pageSize = peoplePageSize): { first: number; last: number } {
  const before = (page - 1) * pageSize;
  return { first: before + 1, last: before + itemCount };
}
