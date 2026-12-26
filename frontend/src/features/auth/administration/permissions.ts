import type { Role } from '../../../shared/roles';
import type { Assignment, Session } from '../../../shared/session';
import type { Account } from './administration-api';

type Actor = Pick<Session, 'id'> & { activeAssignment: Pick<Assignment, 'role'> };
type Target = Pick<Account, 'id'>;

/** Only Admin IT grants and revokes roles and locks accounts. A Dean sees the list. */
export function canManageAccounts(actor: Actor): boolean {
  return actor.activeAssignment.role === 'Admin';
}

/** Another Admin has to give a role to an Admin, so nobody decides about their own rights. */
export function canGrant(actor: Actor, target: Target): boolean {
  return canManageAccounts(actor) && target.id !== actor.id;
}

export function canRevoke(actor: Actor, target: Target, role: Role): boolean {
  const isOwnAdminRole = target.id === actor.id && role === 'Admin';
  return canManageAccounts(actor) && !isOwnAdminRole;
}

export function canChangeStatus(actor: Actor, target: Target): boolean {
  return canManageAccounts(actor) && target.id !== actor.id;
}
