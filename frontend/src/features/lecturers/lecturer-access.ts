import type { Role } from '../../shared/roles';

const academicRoles: Role[] = ['Dean', 'ViceDean', 'DepartmentHead', 'Lecturer'];
const listRoles: Role[] = ['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary'];

export function canListLecturers(activeRole: Role): boolean {
  return listRoles.includes(activeRole);
}

/** People with an academic role are lecturers, so they have a profile whatever role they use now. */
export function hasLecturerProfile(assignments: readonly { role: Role }[]): boolean {
  return assignments.some(({ role }) => academicRoles.includes(role));
}
