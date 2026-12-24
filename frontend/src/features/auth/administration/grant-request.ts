import type { Role } from '../../../shared/roles';
import type { Portfolio } from '../../../shared/session';
import type { Account, Department } from './administration-api';

export type GrantChoice = { role: Role; facultyId: string; departmentId: string; portfolio: Portfolio };

/** The person's own department when it belongs to the faculty, otherwise an empty choice. */
export function ownDepartmentIn(facultyId: string, account: Pick<Account, 'departmentId'>, departments: readonly Department[]): string {
  const own = departments.find(department => department.id === account.departmentId);
  return own?.facultyId === facultyId ? own.id : '';
}

export function isGrantComplete({ role, facultyId, departmentId }: GrantChoice): boolean {
  if (role === 'Admin') return true;
  return facultyId !== '' && (role !== 'DepartmentHead' || departmentId !== '');
}

/** A choice that does not belong to the role is not sent. */
export function buildGrantRequest({ role, facultyId, departmentId, portfolio }: GrantChoice) {
  const usesDepartment = role === 'DepartmentHead' || role === 'Lecturer';
  return {
    role,
    facultyId: role === 'Admin' ? null : facultyId,
    departmentId: usesDepartment && departmentId ? departmentId : null,
    portfolio: role === 'ViceDean' ? portfolio : null,
  };
}
