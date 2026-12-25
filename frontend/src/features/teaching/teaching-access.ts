import type { Role } from '../../shared/roles';
import type { Portfolio } from '../../shared/session';

export type ActiveRole = { role: Role; portfolio: Portfolio | null };

/** Teaching belongs to the training portfolio, so the Vice Dean for research has none of these screens. */
function isResearchViceDean({ role, portfolio }: ActiveRole): boolean {
  return role === 'ViceDean' && portfolio !== 'training';
}

export function canSeePlans(active: ActiveRole): boolean {
  return active.role !== 'Lecturer' && !isResearchViceDean(active);
}

export function hasOwnTeaching(active: ActiveRole): boolean {
  return active.role !== 'Admin' && active.role !== 'Secretary' && !isResearchViceDean(active);
}
