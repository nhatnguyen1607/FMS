import { roleBadgeTone } from '../../../shared/role-badge';
import { compareRoles, roleLabels } from '../../../shared/roles';
import { formatAssignmentScope, portfolioLabels } from '../../../shared/session';
import type { Assignment, Session } from '../../../shared/session';
import { StatusBadge } from '../../../shared/StatusBadge';
import { WorkspaceUser } from '../../../shared/WorkspaceFrame';
import { resolveAccountRowLocation } from './account-location';
import { hasNoRights, missingLabel, statusLabels } from './administration-api';
import type { Account, Department } from './administration-api';
import { canChangeStatus, canGrant, canManageAccounts, canRevoke } from './permissions';

type RowHandlers = {
  onGrant: (account: Account) => void;
  onRevoke: (account: Account, assignment: Assignment) => void;
  onToggleLock: (account: Account) => void;
};

export function PeopleTable({ session, accounts, departments, busy, ...handlers }: RowHandlers & {
  session: Session;
  accounts: Account[];
  departments: Department[];
  busy: boolean;
}) {
  const departmentsById = new Map(departments.map(department => [department.id, department]));

  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách người dùng">
    <table className="workspace-table admin-account-table">
      <thead><tr>
        <th scope="col">Người dùng</th>
        <th scope="col">Khoa</th>
        <th scope="col">Bộ môn</th>
        <th scope="col">Vai trò</th>
        <th scope="col">Trạng thái</th>
        {canManageAccounts(session) && <th scope="col" colSpan={2}>Thao tác</th>}
      </tr></thead>
      {accounts.map(account => <AccountRows key={account.id} session={session} account={account}
        departmentsById={departmentsById} busy={busy} {...handlers} />)}
    </table>
  </div>;
}

function AccountRows({ session, account, departmentsById, busy, onGrant, onRevoke, onToggleLock }: RowHandlers & {
  session: Session;
  account: Account;
  departmentsById: ReadonlyMap<string, Department>;
  busy: boolean;
}) {
  const sortedAssignments = [...account.assignments].sort((a, b) => compareRoles(a.role, b.role));
  const rows: (Assignment | null)[] = sortedAssignments.length > 0 ? sortedAssignments : [null];
  const rowSpan = rows.length > 1 ? rows.length : undefined;
  const canManage = canManageAccounts(session);
  const isBlocked = account.status === 'BLOCKED';

  return <tbody className="account-group">
    {rows.map((assignment, index) => {
      const location = resolveAccountRowLocation(account, assignment, departmentsById);
      return <tr key={assignment?.id ?? 'none'} className={index > 0 ? 'account-row-extra' : undefined}>
        {index === 0 && <th scope="rowgroup" rowSpan={rowSpan} className="account-cell-user">
          <WorkspaceUser name={account.name} role={account.email ?? account.staffCode ?? undefined} />
        </th>}
        <td className="account-cell-faculty" data-label="Khoa">{location.faculty ?? <span className="workspace-muted">—</span>}</td>
        <td className="account-cell-department" data-label="Bộ môn">{location.department ?? <span className="workspace-muted">—</span>}</td>
        <td className="account-cell-role" data-label="Vai trò"><RoleValue account={account} assignment={assignment} /></td>
        {index === 0 && <td rowSpan={rowSpan} className="account-cell-status" data-label="Trạng thái">
          <StatusBadge tone={isBlocked ? 'danger' : 'success'}>{statusLabels[account.status]}</StatusBadge>
          {account.noLongerReceived && <div className="account-missing"><StatusBadge tone="warning">{missingLabel}</StatusBadge></div>}
        </td>}
        {canManage && <td className="account-cell-revoke">
          {assignment && canRevoke(session, account, assignment.role) && <button className="workspace-button workspace-danger" type="button" disabled={busy}
            aria-label={`Thu hồi ${roleLabels[assignment.role]} của ${account.name} tại ${formatAssignmentScope(assignment)}`}
            onClick={() => onRevoke(account, assignment)}>Thu hồi</button>}
        </td>}
        {canManage && index === 0 && <td rowSpan={rowSpan} className="account-cell-account">
          <div className="account-actions">
            {canGrant(session, account) && <button className="workspace-button" type="button" id={`grant-${account.id}`} disabled={busy}
              aria-label={`Cấp quyền cho ${account.name}`} onClick={() => onGrant(account)}>Cấp quyền</button>}
            {canChangeStatus(session, account) && <button className="workspace-button workspace-quiet" type="button" disabled={busy}
              aria-label={`${isBlocked ? 'Mở khóa' : 'Khóa'} tài khoản của ${account.name}`} onClick={() => onToggleLock(account)}>{isBlocked ? 'Mở khóa' : 'Khóa'}</button>}
          </div>
        </td>}
      </tr>;
    })}
  </tbody>;
}

function RoleValue({ account, assignment }: { account: Account; assignment: Assignment | null }) {
  if (!assignment) {
    return hasNoRights(account)
      ? <StatusBadge tone="warning">Chưa có quyền</StatusBadge>
      : <StatusBadge tone="neutral">Có quyền ở Khoa khác</StatusBadge>;
  }
  return <div className="account-role-value">
    <StatusBadge tone={roleBadgeTone(assignment.role)}>{roleLabels[assignment.role]}</StatusBadge>
    {assignment.portfolio && <span className={`account-role-area${assignment.portfolio === 'research' ? ' is-research' : ''}`}>
      {portfolioLabels[assignment.portfolio]}
    </span>}
  </div>;
}
