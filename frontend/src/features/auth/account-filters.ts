import type { Role } from '../../shared/roles';
import type { Assignment } from './auth-api';

export type Faculty = { id: string; name: string };
export type Department = { id: string; facultyId: string; name: string };
export type AccountStatus = 'ACTIVE' | 'BLOCKED';
export type Account = {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  status: AccountStatus;
  departmentId: string | null;
  assignedElsewhere: boolean;
  assignments: Assignment[];
};

export type RoleFilter = '' | Role | 'unassigned';
export type AccountFilters = {
  query: string;
  facultyId: string;
  departmentId: string;
  role: RoleFilter;
};

export const emptyAccountFilters: AccountFilters = {
  query: '',
  facultyId: '',
  departmentId: '',
  role: '',
};

export function hasNoRights(account: Account): boolean {
  return account.assignments.length === 0 && !account.assignedElsewhere;
}

export function hasActiveAccountFilters(filters: AccountFilters): boolean {
  return filters.query.trim() !== ''
    || filters.facultyId !== ''
    || filters.departmentId !== ''
    || filters.role !== '';
}

export function matchesAccountFilters(
  account: Account,
  departmentFacultyById: ReadonlyMap<string, string>,
  filters: AccountFilters,
): boolean {
  const term = filters.query.trim().toLocaleLowerCase('vi-VN');
  if (term && ![account.name, account.email ?? '', account.staffCode ?? ''].some(value => value.toLocaleLowerCase('vi-VN').includes(term))) {
    return false;
  }

  const ownFacultyId = account.departmentId ? (departmentFacultyById.get(account.departmentId) ?? null) : null;

  if (filters.role === 'unassigned') {
    if (!hasNoRights(account)) return false;
    if (filters.facultyId !== '' && ownFacultyId !== filters.facultyId) return false;
  } else if (filters.role !== '') {
    const matchesRole = account.assignments.some(assignment =>
      assignment.role === filters.role
      && (filters.facultyId === '' || assignment.facultyId === filters.facultyId));
    if (!matchesRole) return false;
  } else if (filters.facultyId !== '') {
    const matchesFaculty = ownFacultyId === filters.facultyId
      || account.assignments.some(assignment => assignment.facultyId === filters.facultyId);
    if (!matchesFaculty) return false;
  }

  if (filters.departmentId !== '') {
    const matchesDepartment = account.departmentId === filters.departmentId
      || account.assignments.some(assignment => assignment.departmentId === filters.departmentId);
    if (!matchesDepartment) return false;
  }

  return true;
}

export function filterAccounts(
  accounts: readonly Account[],
  departments: readonly Department[],
  filters: AccountFilters,
): Account[] {
  const departmentFacultyById = new Map(departments.map(department => [department.id, department.facultyId]));
  return accounts.filter(account => matchesAccountFilters(account, departmentFacultyById, filters));
}
