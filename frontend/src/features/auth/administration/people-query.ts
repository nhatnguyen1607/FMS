import { listPageSize, listPath } from '../../../shared/list-query';
import type { Role } from '../../../shared/roles';
import type { AccountStatus } from './administration-api';

export type RoleFilter = '' | Role | 'unassigned';
export type PeopleFilterValues = {
  search: string;
  facultyId: string;
  departmentId: string;
  role: RoleFilter;
  status: '' | AccountStatus | 'MISSING';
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

export function peoplePath({ search, facultyId, departmentId, role, status, page }: Partial<PeopleQuery>, pageSize = listPageSize): string {
  return listPath('/users', { search, facultyId, departmentId, role, status }, page, pageSize);
}
