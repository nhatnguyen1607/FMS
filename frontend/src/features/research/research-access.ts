import type { Role } from '../../shared/roles';
import type { ActiveRole } from '../../shared/session';

const reviewers: readonly Role[] = ['Admin', 'Dean', 'DepartmentHead', 'Secretary'];

/** Sees the outputs of other people. Research belongs to the Vice Dean for research, not to the one for training. */
export function canSeeOutputs({ role, portfolio }: ActiveRole): boolean {
  return reviewers.includes(role) || (role === 'ViceDean' && portfolio === 'research');
}

export function canDeclare({ role }: ActiveRole): boolean {
  return role !== 'Admin' && role !== 'Secretary';
}

export function canDecideOutputs({ role, portfolio }: ActiveRole): boolean {
  return role === 'Secretary' || role === 'Dean' || (role === 'ViceDean' && portfolio === 'research');
}

export function canExportOutputs(role: Role): boolean {
  return role === 'Dean';
}
