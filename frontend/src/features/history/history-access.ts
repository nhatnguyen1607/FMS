import type { Role } from '../../shared/roles';

export function canSeeHistory(role: Role): boolean {
  return role === 'Admin';
}
