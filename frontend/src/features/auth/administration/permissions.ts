import { roleOrder } from '../../../shared/roles';
import type { Role } from '../../../shared/roles';
import type { Assignment, Session } from '../../../shared/session';
import type { Account } from './administration-api';

type Actor = Pick<Session, 'id'> & { activeAssignment: Pick<Assignment, 'role'> };
type Target = Pick<Account, 'id'>;

const delegatedRoles: Role[] = ['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'];

function isAdmin(actor: Actor): boolean {
  return actor.activeAssignment.role === 'Admin';
}

export function grantableRoles(actor: Actor): Role[] {
  return roleOrder.filter(role => isAdmin(actor) || delegatedRoles.includes(role));
}

export function canGrant(actor: Actor, target: Target): boolean {
  return isAdmin(actor) || target.id !== actor.id;
}

export function canRevoke(actor: Actor, target: Target, role: Role): boolean {
  const isOwnAdminRole = target.id === actor.id && role === 'Admin';
  return grantableRoles(actor).includes(role) && !isOwnAdminRole;
}

export function canChangeStatus(actor: Actor, target: Target): boolean {
  return isAdmin(actor) && target.id !== actor.id;
}
