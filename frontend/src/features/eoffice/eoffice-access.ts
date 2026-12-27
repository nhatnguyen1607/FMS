import { isDeanInPerson } from '../../shared/session';
import type { ActiveRole, Assignment } from '../../shared/session';
import type { RequestKind } from './eoffice-api';

export function canSeeRequests({ role }: ActiveRole): boolean {
  return role !== 'Admin' && role !== 'Lecturer';
}

export function canSeeOwnRequests({ role }: ActiveRole): boolean {
  return role !== 'Dean' && role !== 'Admin';
}

/** A Secretary teaches no class, and writes referral letters from the list of the faculty. */
export function ownRequestKindsFor({ role }: Pick<ActiveRole, 'role'>): readonly RequestKind[] {
  return role === 'Secretary' ? ['LEAVE', 'TRAVEL', 'PURCHASE'] : ['LEAVE', 'TRAVEL', 'CLASS_CHANGE', 'PURCHASE'];
}

export function canDecideRequests({ role }: ActiveRole): boolean {
  return role === 'Dean' || role === 'ViceDean' || role === 'DepartmentHead';
}

export function canManageDelegations(active: ActiveRole): boolean {
  return isDeanInPerson(active);
}

/** Nobody can decide on a request of the Dean, so a Dean creates none, whichever role is active. */
export function isDeanOfFaculty(
  { facultyId }: Pick<Assignment, 'facultyId'>,
  assignments: readonly Pick<Assignment, 'role' | 'facultyId' | 'actingUntil'>[],
): boolean {
  return assignments.some(assignment => isDeanInPerson(assignment) && assignment.facultyId === facultyId);
}

export function canCreateReferral({ role }: ActiveRole): boolean {
  return role === 'Secretary';
}

/** A Vice Dean and a Secretary work outside the departments, and nobody approves the own request as a department head. */
export function skipsDepartmentStep(
  active: Pick<Assignment, 'role' | 'facultyId' | 'departmentId'>,
  assignments: readonly Pick<Assignment, 'role' | 'facultyId' | 'departmentId'>[],
): boolean {
  return active.role === 'DepartmentHead' || active.role === 'ViceDean' || active.role === 'Secretary'
    || assignments.some(assignment => assignment.role === 'DepartmentHead'
      && assignment.facultyId === active.facultyId
      && (active.departmentId === null || assignment.departmentId === active.departmentId));
}
