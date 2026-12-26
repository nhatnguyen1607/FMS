import type { ActiveRole, Assignment } from '../../shared/session';

export function canSeeRequests({ role }: ActiveRole): boolean {
  return role !== 'Lecturer';
}

export function canSeeOwnRequests({ role }: ActiveRole): boolean {
  return role === 'Lecturer' || role === 'DepartmentHead';
}

export function canDecideRequests({ role }: ActiveRole): boolean {
  return role === 'Dean' || role === 'ViceDean' || role === 'DepartmentHead';
}

export function canManageDelegations({ role }: ActiveRole): boolean {
  return role === 'Dean';
}

/** Nobody can decide on a request of the Dean, so a Dean creates none, whichever role is active. */
export function isDeanOfFaculty(
  { facultyId }: Pick<Assignment, 'facultyId'>,
  assignments: readonly Pick<Assignment, 'role' | 'facultyId'>[],
): boolean {
  return assignments.some(assignment => assignment.role === 'Dean' && assignment.facultyId === facultyId);
}

export function canCreateReferral({ role }: ActiveRole): boolean {
  return role === 'Secretary';
}

export function isDepartmentHeadForOwnRequest(
  active: Pick<Assignment, 'role' | 'facultyId' | 'departmentId'>,
  assignments: readonly Pick<Assignment, 'role' | 'facultyId' | 'departmentId'>[],
): boolean {
  return active.role === 'DepartmentHead'
    || assignments.some(assignment => assignment.role === 'DepartmentHead'
      && assignment.facultyId === active.facultyId
      && (active.departmentId === null || assignment.departmentId === active.departmentId));
}
