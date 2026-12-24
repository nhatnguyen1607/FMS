import { roleBadgeTone } from '../../shared/role-badge';
import { compareRoles, roleLabels } from '../../shared/roles';
import type { Role } from '../../shared/roles';
import { StatusBadge } from '../../shared/StatusBadge';

export function RoleBadges({ roles }: { roles: readonly Role[] }) {
  return <div className="lecturer-roles">
    {[...roles].sort(compareRoles).map(role => <StatusBadge tone={roleBadgeTone(role)} key={role}>{roleLabels[role]}</StatusBadge>)}
  </div>;
}
