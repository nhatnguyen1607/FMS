import type { Role } from '../../shared/roles';
import { isViceDeanOutsideTraining } from '../../shared/session';
import type { ActiveRole } from '../../shared/session';

export function canSeePlans(active: ActiveRole): boolean {
  return active.role !== 'Admin' && active.role !== 'Lecturer' && !isViceDeanOutsideTraining(active);
}

export function hasOwnTeaching(active: ActiveRole): boolean {
  return active.role !== 'Admin' && active.role !== 'Secretary' && !isViceDeanOutsideTraining(active);
}

export function canExportPlan(role: Role): boolean {
  return role === 'Dean' || role === 'Secretary';
}
