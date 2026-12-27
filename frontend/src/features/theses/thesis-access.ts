import type { Role } from '../../shared/roles';
import { isViceDeanOutsideTraining } from '../../shared/session';
import type { ActiveRole } from '../../shared/session';

export function canSeeTheses(active: ActiveRole): boolean {
  return active.role !== 'Admin' && !isViceDeanOutsideTraining(active);
}

export function canRegister(role: Role): boolean {
  return role === 'Secretary' || role === 'DepartmentHead';
}

export function canExportTheses(role: Role): boolean {
  return role === 'Dean' || role === 'Secretary';
}
