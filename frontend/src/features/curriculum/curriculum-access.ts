import type { Role } from '../../shared/roles';
import { isViceDeanOutsideTraining } from '../../shared/session';
import type { ActiveRole } from '../../shared/session';

export function canSeePrograms(active: ActiveRole): boolean {
  return active.role !== 'Admin' && active.role !== 'Lecturer' && !isViceDeanOutsideTraining(active);
}

/** A lecturer sees the courses they teach; the server decides which ones these are. */
export function canSeeSyllabuses(active: ActiveRole): boolean {
  return active.role !== 'Admin' && !isViceDeanOutsideTraining(active);
}

export function canExportSyllabuses(role: Role): boolean {
  return role === 'Secretary';
}
