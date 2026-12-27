import { isViceDeanOutsideTraining } from '../../shared/session';
import type { ActiveRole } from '../../shared/session';

export function canSeeClasses(active: ActiveRole): boolean {
  return active.role !== 'Admin' && !isViceDeanOutsideTraining(active);
}

export function canSeeNotebook(active: ActiveRole): boolean {
  return canSeeClasses(active);
}

export function canSeeResults({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean'
    || (role === 'ViceDean' && portfolio === 'training')
    || role === 'Secretary'
    || role === 'Lecturer';
}

export function canSeeScholarships(active: ActiveRole): boolean {
  return canSeeResults(active);
}

export function canSeeGrades({ role, portfolio }: ActiveRole): boolean {
  return role === 'Dean'
    || (role === 'ViceDean' && portfolio === 'training')
    || role === 'Secretary'
    || role === 'DepartmentHead';
}

export function canFilterGradesByDepartment(active: ActiveRole): boolean {
  return canSeeGrades(active) && active.role !== 'DepartmentHead';
}

export function canWriteEntry({ role }: ActiveRole): boolean {
  return role === 'Lecturer';
}

export function canExportNotebook({ role }: ActiveRole): boolean {
  return role === 'Dean' || role === 'Secretary';
}
