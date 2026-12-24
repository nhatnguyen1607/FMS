import type { Account, Department } from './account-filters';
import type { Assignment } from './auth-api';

export type AccountRowLocation = {
  faculty: string | null;
  department: string | null;
};

export function resolveAccountRowLocation(
  account: Pick<Account, 'departmentId'>,
  assignment: Assignment | null,
  facultiesById: ReadonlyMap<string, string>,
  departmentsById: ReadonlyMap<string, Department>,
): AccountRowLocation {
  const ownDepartment = account.departmentId ? (departmentsById.get(account.departmentId) ?? null) : null;

  if (assignment) {
    if (assignment.role === 'Admin') {
      return { faculty: 'Toàn trường', department: null };
    }

    const faculty = assignment.facultyName
      ?? (assignment.facultyId ? (facultiesById.get(assignment.facultyId) ?? null) : null);

    const assignmentDepartment = assignment.departmentName
      ?? (assignment.departmentId ? (departmentsById.get(assignment.departmentId)?.name ?? null) : null);
    const sameFacultyOwnDepartment = ownDepartment
      && assignment.facultyId !== null
      && ownDepartment.facultyId === assignment.facultyId
      ? ownDepartment.name
      : null;

    return {
      faculty,
      department: assignmentDepartment ?? sameFacultyOwnDepartment,
    };
  }

  if (!ownDepartment) {
    return { faculty: null, department: null };
  }

  return {
    faculty: facultiesById.get(ownDepartment.facultyId) ?? null,
    department: ownDepartment.name,
  };
}
