import type { Role } from './roles';
import type { BadgeTone } from './StatusBadge';

export function roleBadgeTone(role: Role): BadgeTone {
  if (role === 'Admin' || role === 'Dean' || role === 'ViceDean') return 'info';
  return 'neutral';
}
