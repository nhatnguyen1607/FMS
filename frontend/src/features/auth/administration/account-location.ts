import type { Assignment } from '../../../shared/session';
import type { Account, Department } from './administration-api';

export type AccountRowLocation = {
  faculty: string | null;
  department: string | null;
};

export function resolveAccountRowLocation(
  account: Pick<Account, 'departmentId'>,
  assignment: Assignment | null,
  departmentsById: ReadonlyMap<string, Department>,
): AccountRowLocation {
  const ownDepartment = account.departmentId ? (departmentsById.get(account.departmentId) ?? null) : null;

  if (!assignment) {
    return { faculty: ownDepartment?.facultyName ?? null, department: ownDepartment?.name ?? null };
  }
  if (assignment.role === 'Admin') {
    return { faculty: 'Toàn trường', department: null };
  }

  const worksInThisFaculty = ownDepartment !== null && ownDepartment.facultyId === assignment.facultyId;
  return {
    faculty: assignment.facultyName,
    department: assignment.departmentName ?? (worksInThisFaculty ? ownDepartment.name : null),
  };
}
