import { useEffect, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Icon } from '../../shared/Icons';
import { compareRoles, roleLabels, roleOrder } from '../../shared/roles';
import type { Role } from '../../shared/roles';
import { StatCards } from '../../shared/StatCards';
import { StatusBadge } from '../../shared/StatusBadge';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { emptyAccountFilters, filterAccounts, hasActiveAccountFilters, hasNoRights } from './account-filters';
import type { Account, AccountFilters, Department, Faculty, RoleFilter } from './account-filters';
import { resolveAccountRowLocation } from './account-location';
import { appRequest, formatAssignmentScope, portfolioLabels } from './auth-api';
import type { Assignment, Portfolio, Session } from './auth-api';
import { roleBadgeTone } from './profile-utils';
import './administration.css';

type Overview = { faculties: Faculty[]; departments: Department[]; accounts: Account[] };
const api = '/api/v1/administration';
const delegated: Role[] = ['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'];
const numbers = new Intl.NumberFormat('vi-VN');

type Tab = 'faculties' | 'accounts';
type Feedback = { tab: Tab; notice?: string; error?: string };

export function AdministrationPage({ session, tab, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOwnRightsChange }: {
  session: Session;
  tab: Tab;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOwnRightsChange: () => Promise<void>;
}) {
  const isAdmin = session.activeAssignment.role === 'Admin';
  const [view, setView] = useState<Overview | null>(null);
  const [loadError, setLoadError] = useState('');
  const [retryCount, setRetryCount] = useState(0);
  const [feedback, setFeedback] = useState<Feedback | null>(null);
  const [busy, setBusy] = useState(false);
  const [facultyEdit, setFacultyEdit] = useState<Faculty | null>(null);
  const [facultyName, setFacultyName] = useState('');
  const [grantUserId, setGrantUserId] = useState<string | null>(null);
  const [grantRole, setGrantRole] = useState<Role>('Lecturer');
  const [grantFacultyId, setGrantFacultyId] = useState('');
  const [grantDepartmentId, setGrantDepartmentId] = useState('');
  const [grantPortfolio, setGrantPortfolio] = useState<Portfolio>('training');
  const [filters, setFilters] = useState<AccountFilters>(emptyAccountFilters);
  const managedRoles = roleOrder.filter(key => isAdmin || delegated.includes(key));

  useEffect(() => {
    const controller = new AbortController();
    appRequest<Overview>(`${api}/overview`, 'GET', undefined, controller.signal)
      .then(data => {
        if (controller.signal.aborted) return;
        setView(data);
        setLoadError('');
      })
      .catch(reason => {
        if (!controller.signal.aborted) setLoadError(reason.message);
      });
    return () => controller.abort();
  }, [retryCount]);

  function openGrant(account: Account) {
    const ownFacultyId = account.departmentId
      ? (view?.departments.find(department => department.id === account.departmentId)?.facultyId ?? '')
      : '';
    setGrantUserId(account.id);
    setGrantRole('Lecturer');
    setGrantFacultyId(session.activeAssignment.facultyId ?? ownFacultyId);
    setGrantDepartmentId(account.departmentId ?? '');
    setGrantPortfolio('training');
  }

  async function mutate(path: string, method: string, success: string, after?: () => void, body?: unknown) {
    let notice = '';
    setBusy(true);
    setFeedback(null);
    try {
      await appRequest(`${api}${path}`, method, body);
      notice = success;
      setFeedback({ tab, notice });
      after?.();
      setView(await appRequest<Overview>(`${api}/overview`, 'GET'));
      setLoadError('');
    } catch (reason) {
      setFeedback({ tab, notice, error: reason instanceof Error ? reason.message : 'Không thể lưu thay đổi.' });
    } finally { setBusy(false); }
  }

  function refreshOwnRights(userId: string) {
    if (userId === session.id) void onOwnRightsChange();
  }

  function saveFaculty(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void mutate(facultyEdit ? `/faculties/${facultyEdit.id}` : '/faculties', facultyEdit ? 'PUT' : 'POST',
      facultyEdit ? 'Đã cập nhật Khoa.' : 'Đã thêm Khoa.', () => { setFacultyEdit(null); setFacultyName(''); }, { name: facultyName });
  }

  const grantTarget = view?.accounts.find(account => account.id === grantUserId) ?? null;
  const grantFacultyDepartments = view && grantFacultyId
    ? view.departments.filter(department => department.facultyId === grantFacultyId)
    : [];
  const effectiveGrantDepartmentId = grantFacultyDepartments.some(department => department.id === grantDepartmentId)
    ? grantDepartmentId
    : '';
  const cannotSubmitGrant = (grantRole !== 'Admin' && !grantFacultyId)
    || (grantRole === 'DepartmentHead' && (grantFacultyDepartments.length === 0 || !effectiveGrantDepartmentId));

  function saveGrant(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!grantTarget || cannotSubmitGrant) return;
    void mutate('/assignments', 'POST', 'Đã cấp quyền cho người dùng.', () => { setGrantUserId(null); refreshOwnRights(grantTarget.id); }, {
      userId: grantTarget.id,
      role: grantRole,
      facultyId: grantRole === 'Admin' ? null : grantFacultyId,
      departmentId: grantRole === 'DepartmentHead' ? effectiveGrantDepartmentId : null,
      portfolio: grantRole === 'ViceDean' ? grantPortfolio : null,
    });
  }

  // An answer can arrive after a tab change; it belongs to the tab where the action started.
  if (feedback && feedback.tab !== tab) setFeedback(null);
  const { error = '', notice = '' } = feedback?.tab === tab ? feedback : {};
  const shownError = error || loadError || sessionError;
  const heading = tab === 'faculties' ? 'Quản lý Khoa' : 'Người dùng và quyền';
  const subtitle = tab === 'faculties'
    ? 'Danh mục các Khoa trực thuộc VKU'
    : isAdmin
      ? 'Danh sách tài khoản và phân quyền trên toàn trường'
      : `Danh sách tài khoản và phân quyền tại ${session.activeAssignment.facultyName ?? 'Khoa'}`;
  const filteredAccounts = view ? filterAccounts(view.accounts, view.departments, filters) : [];
  const filterActive = hasActiveAccountFilters(filters);
  const departmentFilterFacultyId = isAdmin ? filters.facultyId : session.activeAssignment.facultyId;
  const filterDepartments = view?.departments.filter(department => department.facultyId === departmentFilterFacultyId) ?? [];
  const facultiesById = new Map((view?.faculties ?? []).map(faculty => [faculty.id, faculty.name]));
  const departmentsById = new Map((view?.departments ?? []).map(department => [department.id, department]));
  const unassignedCount = view ? view.accounts.filter(hasNoRights).length : 0;
  const facultyAccountCounts = new Map<string, number>();
  if (view) {
    for (const account of view.accounts) {
      const seen = new Set<string>();
      for (const assignment of account.assignments) {
        if (assignment.facultyId) seen.add(assignment.facultyId);
      }
      for (const facultyId of seen) {
        facultyAccountCounts.set(facultyId, (facultyAccountCounts.get(facultyId) ?? 0) + 1);
      }
    }
  }

  const activeRole = session.activeAssignment.role;

  return <WorkspaceFrame
    className="administration"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={isAdmin ? 'Quản trị toàn trường' : (session.activeAssignment.facultyName ?? 'Toàn trường')} current={tab === 'faculties' ? 'Các Khoa' : 'Người dùng và quyền'} />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[activeRole]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>{heading}</h1>
          <p>{subtitle}</p>
        </div>
      </div>
      {shownError && <div className="workspace-load-error" role="alert">
        <span>{shownError}</span>
        {!view && loadError && <button className="workspace-button" type="button" onClick={() => { setLoadError(''); setRetryCount(count => count + 1); }}>Thử lại</button>}
      </div>}
      {notice && <p className="workspace-success" role="status">{notice}</p>}
      {!view && !loadError && <div className="workspace-panel admin-loading" role="status" aria-busy="true">Đang tải dữ liệu quản trị…</div>}
      {view && tab === 'faculties' && <>
        <StatCards title="Tổng quan quản trị" hideTitle items={[
          { label: 'Khoa', icon: 'building', tone: 'info', value: numbers.format(view.faculties.length), detail: 'Đơn vị đào tạo trực thuộc' },
          { label: 'Người dùng', icon: 'person', tone: 'success', value: numbers.format(view.accounts.length), detail: 'Tổng số người dùng trong hệ thống' },
          { label: 'Chưa có quyền', icon: unassignedCount === 0 ? 'check' : 'alert', tone: unassignedCount === 0 ? 'success' : 'warning', value: numbers.format(unassignedCount), detail: unassignedCount === 0 ? 'Tất cả người dùng đã có quyền' : 'Người dùng cần được cấp quyền' },
        ]} />
        <div className="admin-columns">
          <section className="workspace-panel" aria-label="Danh sách Khoa">
            <div className="workspace-panel-header"><h2>Danh sách Khoa <span className="workspace-count">{view.faculties.length}</span></h2></div>
            {view.faculties.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách Khoa">
              <table className="workspace-table admin-faculty-table">
                <thead><tr>
                  <th scope="col">Khoa</th>
                  <th scope="col" className="workspace-num">Người dùng</th>
                  <th scope="col">Thao tác</th>
                </tr></thead>
                <tbody>{view.faculties.map(faculty => <tr key={faculty.id}>
                  <th scope="row"><div className="faculty-name"><span className="entity-icon"><Icon name="building" size={19} /></span><strong>{faculty.name}</strong></div></th>
                  <td className="workspace-num">{numbers.format(facultyAccountCounts.get(faculty.id) ?? 0)}</td>
                  <td className="admin-actions-cell"><div className="admin-inline">
                    <button className="workspace-button admin-edit" type="button" onClick={() => { setFacultyEdit(faculty); setFacultyName(faculty.name); }} disabled={busy} aria-label={`Sửa ${faculty.name}`}>Sửa</button>
                    <button className="workspace-button admin-danger" type="button" onClick={() => {
                      if (window.confirm(`Xóa ${faculty.name}?`)) void mutate(`/faculties/${faculty.id}`, 'DELETE', 'Đã xóa Khoa.', () => {
                        if (facultyEdit?.id === faculty.id) { setFacultyEdit(null); setFacultyName(''); }
                      });
                    }} disabled={busy} aria-label={`Xóa ${faculty.name}`}>Xóa</button>
                  </div></td>
                </tr>)}</tbody>
              </table>
            </div> : <p className="admin-empty">Chưa có Khoa nào. Dùng biểu mẫu bên cạnh để thêm Khoa mới.</p>}
          </section>
          <form className="workspace-panel admin-form" onSubmit={saveFaculty}>
            <h2>{facultyEdit ? 'Sửa tên Khoa' : 'Thêm Khoa'}</h2>
            <label>Tên Khoa<input value={facultyName} onChange={event => setFacultyName(event.target.value)} maxLength={150} minLength={2} required /></label>
            <div className="admin-inline"><button className="workspace-button workspace-primary" type="submit" disabled={busy}>{facultyEdit ? 'Lưu thay đổi' : 'Thêm Khoa'}</button>
              {facultyEdit && <button className="workspace-button" type="button" onClick={() => { setFacultyEdit(null); setFacultyName(''); }}>Hủy</button>}
            </div>
          </form>
        </div>
      </>}
      {view && tab === 'accounts' && <>
        <div className="admin-toolbar" aria-label="Bộ lọc người dùng">
          <div className={`admin-filters${isAdmin ? '' : ' admin-filters-scoped'}`}>
            <label>Tìm người dùng
              <span className="admin-search">
                <Icon name="search" size={17} />
                <input type="search" value={filters.query} onChange={event => setFilters(prev => ({ ...prev, query: event.target.value }))} placeholder="Tên, email hoặc mã cán bộ" />
              </span>
            </label>
            {isAdmin && <label>Khoa
              <select value={filters.facultyId} onChange={event => setFilters(prev => ({ ...prev, facultyId: event.target.value, departmentId: '' }))}>
                <option value="">Tất cả Khoa</option>
                {view.faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
              </select>
            </label>}
            <label>Bộ môn
              <select
                value={filters.departmentId}
                disabled={filterDepartments.length === 0}
                onChange={event => setFilters(prev => ({ ...prev, departmentId: event.target.value }))}>
                {!departmentFilterFacultyId
                  ? <option value="">Chọn Khoa trước</option>
                  : filterDepartments.length === 0
                    ? <option value="">Khoa này chưa có Bộ môn</option>
                    : <>
                      <option value="">Tất cả Bộ môn</option>
                      {filterDepartments.map(department => <option value={department.id} key={department.id}>{department.name}</option>)}
                    </>}
              </select>
            </label>
            <label>Vai trò
              <select value={filters.role} onChange={event => setFilters(prev => ({ ...prev, role: event.target.value as RoleFilter }))}>
                <option value="">Tất cả vai trò</option>
                {roleOrder.map(id => <option value={id} key={id}>{roleLabels[id]}</option>)}
                <option value="unassigned">Chưa có quyền</option>
              </select>
            </label>
          </div>
          <div className="admin-filter-meta">
            <span className="admin-filter-count" role="status">{numbers.format(filteredAccounts.length)} người dùng</span>
            {filterActive && <button className="workspace-button" type="button" onClick={() => setFilters(emptyAccountFilters)}>Xóa bộ lọc</button>}
          </div>
        </div>
        {grantTarget && <form className="workspace-panel admin-form admin-account-form" onSubmit={saveGrant} key={grantTarget.id}>
          <h2>Cấp quyền cho {grantTarget.name}</h2>
          <div className="admin-form-grid">
            <label>Vai trò
              <select autoFocus value={grantRole} onChange={event => setGrantRole(event.target.value as Role)}>
                {managedRoles.map(id => <option value={id} key={id}>{roleLabels[id]}</option>)}
              </select>
            </label>
            {grantRole !== 'Admin' && <label>Khoa
              <select value={grantFacultyId} onChange={event => { setGrantFacultyId(event.target.value); setGrantDepartmentId(''); }} required>
                <option value="" disabled>Chọn Khoa</option>
                {view.faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
              </select>
            </label>}
            {grantRole === 'DepartmentHead' && (
              grantFacultyId && grantFacultyDepartments.length === 0
                ? <div className="admin-field-note">
                  <span className="admin-field-label">Bộ môn</span>
                  <p className="admin-hint" role="status">Khoa này chưa có Bộ môn.</p>
                </div>
                : <label>Bộ môn
                  <select value={effectiveGrantDepartmentId} onChange={event => setGrantDepartmentId(event.target.value)} disabled={!grantFacultyId} required>
                    <option value="" disabled>{grantFacultyId ? 'Chọn Bộ môn' : 'Chọn Khoa trước'}</option>
                    {grantFacultyDepartments.map(department => <option value={department.id} key={department.id}>{department.name}</option>)}
                  </select>
                </label>
            )}
            {grantRole === 'ViceDean' && <label>Mảng phụ trách
              <select value={grantPortfolio} onChange={event => setGrantPortfolio(event.target.value as Portfolio)}>
                {Object.entries(portfolioLabels).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
              </select>
            </label>}
          </div>
          <div className="admin-inline">
            <button className="workspace-button workspace-primary" type="submit" disabled={busy || cannotSubmitGrant}>Cấp quyền</button>
            <button className="workspace-button" type="button" onClick={() => setGrantUserId(null)} disabled={busy}>Đóng</button>
          </div>
        </form>}
        <section className="workspace-panel" aria-label="Danh sách người dùng">
          {filteredAccounts.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách người dùng">
            <table className="workspace-table admin-account-table">
              <thead><tr>
                <th scope="col">Người dùng</th>
                <th scope="col">Khoa</th>
                <th scope="col">Bộ môn</th>
                <th scope="col">Vai trò</th>
                <th scope="col">Trạng thái</th>
                <th scope="col" colSpan={2} className="account-head-actions">Thao tác</th>
              </tr></thead>
              {filteredAccounts.map(account => {
                const sortedAssignments = [...account.assignments].sort((a, b) => compareRoles(a.role, b.role));
                const rows: (Assignment | null)[] = sortedAssignments.length > 0 ? sortedAssignments : [null];
                const rowSpan = rows.length > 1 ? rows.length : undefined;
                const canGrant = isAdmin || account.id !== session.id;
                const isBlocked = account.status === 'BLOCKED';

                return <tbody key={account.id} className="account-group">
                  {rows.map((assignment, index) => {
                    const location = resolveAccountRowLocation(account, assignment, facultiesById, departmentsById);
                    const isSelfAdmin = assignment !== null && account.id === session.id && assignment.role === 'Admin';
                    const canRevoke = assignment !== null && (isAdmin || delegated.includes(assignment.role)) && !isSelfAdmin;
                    const scopeText = assignment ? formatAssignmentScope(assignment) : '';

                    return <tr key={assignment?.id ?? 'none'} className={index > 0 ? 'account-row-extra' : 'account-row-first'}>
                      {index === 0 && <th scope="rowgroup" rowSpan={rowSpan} className="account-cell-user">
                        <WorkspaceUser name={account.name} role={account.email ?? account.staffCode ?? undefined} />
                      </th>}
                      <td className="account-cell-faculty" data-label="Khoa">
                        {location.faculty ?? <span className="workspace-muted">—</span>}
                      </td>
                      <td className="account-cell-department" data-label="Bộ môn">
                        {location.department ?? <span className="workspace-muted">—</span>}
                      </td>
                      <td className="account-cell-role" data-label="Vai trò">
                        <div className="account-role-value">
                          {assignment ? <>
                            <StatusBadge tone={roleBadgeTone(assignment.role)}>{roleLabels[assignment.role]}</StatusBadge>
                            {assignment.role === 'ViceDean' && assignment.portfolio && (
                              <span className={`account-role-area${assignment.portfolio === 'research' ? ' is-research' : ''}`}>
                                {portfolioLabels[assignment.portfolio]}
                              </span>
                            )}
                          </> : hasNoRights(account)
                            ? <StatusBadge tone="warning">Chưa có quyền</StatusBadge>
                            : account.assignedElsewhere
                              ? <StatusBadge tone="neutral">Có quyền ở Khoa khác</StatusBadge>
                              : <span className="workspace-muted">—</span>}
                        </div>
                      </td>
                      {index === 0 && <td rowSpan={rowSpan} className="account-cell-status" data-label="Trạng thái">
                        <StatusBadge tone={isBlocked ? 'danger' : 'success'}>
                          {isBlocked ? 'Đã khóa' : 'Đang hoạt động'}
                        </StatusBadge>
                      </td>}
                      <td className="account-cell-revoke">
                        {assignment && canRevoke ? <button className="workspace-button admin-danger" type="button" disabled={busy}
                          aria-label={`Thu hồi ${roleLabels[assignment.role]} của ${account.name} tại ${scopeText}`} onClick={() => {
                            if (window.confirm(`Thu hồi quyền ${roleLabels[assignment.role]} của ${account.name} tại ${scopeText}?`))
                              void mutate(`/assignments/${assignment.id}`, 'DELETE', 'Đã thu hồi quyền.', () => refreshOwnRights(account.id));
                          }}>Thu hồi</button> : null}
                      </td>
                      {index === 0 && <td rowSpan={rowSpan} className="account-cell-grant">
                        {canGrant ? <button className="workspace-button" type="button" disabled={busy}
                          aria-label={`Cấp quyền cho ${account.name}`} onClick={() => openGrant(account)}>Cấp quyền</button> : null}
                      </td>}
                    </tr>;
                  })}
                </tbody>;
              })}
            </table>
          </div> : <div className="admin-empty-state">
            <p className="admin-empty">{filterActive
              ? 'Không có người dùng phù hợp với bộ lọc hiện tại. Hãy thử đổi từ khóa hoặc xóa bộ lọc.'
              : 'Chưa có người dùng nào trong phạm vi này.'}</p>
            {filterActive && <button className="workspace-button" type="button" onClick={() => setFilters(emptyAccountFilters)}>Xóa bộ lọc</button>}
          </div>}
        </section>
      </>}
    </main>
  </WorkspaceFrame>;
}
