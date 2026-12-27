import type { ActiveRole } from '../../shared/session';

/** Everybody who works with students or research looks at projects and conferences. Admin IT only runs the system. */
export function canSeeStudentResearch({ role }: ActiveRole): boolean {
  return role !== 'Admin';
}

export function canRegisterProject({ role }: ActiveRole): boolean {
  return role === 'Lecturer' || role === 'DepartmentHead' || role === 'ViceDean';
}

export function canSeeOtherProjects({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean'
    || role === 'Secretary'
    || role === 'DepartmentHead'
    || (role === 'ViceDean' && portfolio === 'research');
}

export function canFilterProjectsByMine(active: ActiveRole): boolean {
  return canRegisterProject(active) && canSeeOtherProjects(active);
}

export function canFilterProjectsByDepartment({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean'
    || role === 'Secretary'
    || (role === 'ViceDean' && portfolio === 'research');
}

export function canSeeUnapprovedConferences({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean'
    || role === 'Secretary'
    || (role === 'ViceDean' && portfolio === 'research');
}

export function canCreateConference({ role }: ActiveRole): boolean {
  return role === 'Secretary';
}

export function canDecideProjects({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean' || role === 'Secretary' || (role === 'ViceDean' && portfolio === 'research');
}

export function canDecideConferences({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean' || (role === 'ViceDean' && portfolio === 'research');
}
