import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Icon } from '../../shared/Icons';
import { compareRoles, roleLabels, superAdminLabel } from '../../shared/roles';
import type { Role } from '../../shared/roles';
import { StatCards } from '../../shared/StatCards';
import { StatusBadge } from '../../shared/StatusBadge';
import type { BadgeTone } from '../../shared/StatusBadge';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { appRequest } from './auth-api';
import type { Assignment, Session } from './auth-api';
import './administration.css';

type Faculty = { id: string; name: string };
type Account = { id: string; username: string; name: string; email: string | null; isSuperAdmin: boolean; assignments: Assignment[] };
type Overview = { faculties: Faculty[]; accounts: Account[] };
const api = '/api/v1/administration';
const delegated = ['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'];
const numbers = new Intl.NumberFormat('vi-VN');

function roleBadgeTone(role: Role): BadgeTone {
  if (role === 'Admin') return 'strong';
  if (role === 'Dean' || role === 'ViceDean') return 'info';
  return 'neutral';
}

type Tab = 'faculties' | 'accounts';
type Feedback = { tab: Tab; notice?: string; error?: string };

export function AdministrationPage({ session, onExit, onBack, exitDisabled, sessionError }: {
  session: Session; onExit: () => void; onBack?: () => void; exitDisabled: boolean; sessionError: string;
}) {
  const { isSuperAdmin: globalAdmin } = session;
  const [tab, setTab] = useState<Tab>(globalAdmin ? 'faculties' : 'accounts');
  const [view, setView] = useState<Overview | null>(null);
  const [loadError, setLoadError] = useState('');
  const [feedback, setFeedback] = useState<Feedback | null>(null);
  const [busy, setBusy] = useState(false);
  const [facultyEdit, setFacultyEdit] = useState<Faculty | null>(null);
  const [facultyName, setFacultyName] = useState('');
  const [accountMode, setAccountMode] = useState<'create' | 'grant' | null>(null);
  const [role, setRole] = useState('Lecturer');
  const [search, setSearch] = useState('');
  const managedRoles = Object.entries(roleLabels).filter(([key]) => globalAdmin || delegated.includes(key));

  useEffect(() => {
    const controller = new AbortController();
    appRequest<Overview>(`${api}/overview`, 'GET', undefined, controller.signal).then(setView).catch(reason => {
      if (!controller.signal.aborted) setLoadError(reason.message);
    });
    return () => controller.abort();
  }, []);

  function switchTab(next: Tab) {
    if (next === tab) return;
    setTab(next);
    setFeedback(null);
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

  function saveFaculty(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void mutate(facultyEdit ? `/faculties/${facultyEdit.id}` : '/faculties', facultyEdit ? 'PUT' : 'POST',
      facultyEdit ? 'Đã cập nhật Khoa.' : 'Đã thêm Khoa.', () => { setFacultyEdit(null); setFacultyName(''); }, { name: facultyName });
  }

  function saveAccount(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const fields = Object.fromEntries(new FormData(event.currentTarget));
    if (accountMode === 'create') {
      void mutate('/accounts', 'POST', 'Đã tạo tài khoản và cấp quyền.', () => setAccountMode(null), fields);
    } else {
      void mutate('/assignments', 'POST', 'Đã cấp quyền cho tài khoản.', () => setAccountMode(null), fields);
    }
  }

  // An answer can arrive after a tab change; it belongs to the tab where the action started.
  const { error = '', notice = '' } = feedback?.tab === tab ? feedback : {};
  const shownError = error || loadError || sessionError;
  const heading = tab === 'faculties' ? 'Quản lý Khoa' : 'Quản lý tài khoản';
  const term = search.trim().toLocaleLowerCase('vi-VN');
  const accounts = view?.accounts.filter(account => [account.name, account.username, account.email ?? ''].some(value => value.toLocaleLowerCase('vi-VN').includes(term))) ?? [];
  const unassignedCount = view ? view.accounts.filter(account => !account.isSuperAdmin && account.assignments.length === 0).length : 0;
  const facultyAccountCounts = new Map<string, number>();
  if (view) {
    for (const account of view.accounts) {
      const seen = new Set(account.assignments.map(assignment => assignment.facultyId));
      for (const facultyId of seen) {
        facultyAccountCounts.set(facultyId, (facultyAccountCounts.get(facultyId) ?? 0) + 1);
      }
    }
  }

  const activeRole = session.activeAssignment?.role
    ?? (session.roles.find(value => Object.hasOwn(roleLabels, value)) as Role | undefined);
  const signedInRole = globalAdmin ? superAdminLabel : activeRole ? roleLabels[activeRole] : undefined;

  return <WorkspaceFrame className="administration" navigationLabel="Quản trị" navigation={<>
        {onBack && <button type="button" onClick={onBack}><Icon name="dashboard" size={19} />Bảng điều hành</button>}
        {globalAdmin && <button type="button" aria-current={tab === 'faculties' ? 'page' : undefined} onClick={() => switchTab('faculties')}><Icon name="building" size={19} />Các Khoa</button>}
        <button type="button" aria-current={tab === 'accounts' ? 'page' : undefined} onClick={() => switchTab('accounts')}><Icon name="shield" size={19} />Tài khoản và quyền</button>
      </>}
    context={<WorkspaceBreadcrumb area={globalAdmin ? 'Quản trị toàn trường' : (session.activeAssignment?.facultyName ?? 'Quản trị')} current={tab === 'faculties' ? 'Các Khoa' : 'Tài khoản và quyền'} />}
    account={<WorkspaceUser name={session.name} role={signedInRole} />}
    onExit={onExit} exitDisabled={exitDisabled}>
      <main className="dash-main" id="main-content" tabIndex={-1}>
        <div className="dash-page-heading"><div><h1>{heading}</h1><p>{tab === 'faculties' ? 'Danh mục các Khoa của VKU' : session.activeAssignment?.facultyName ?? 'Toàn trường'}</p></div></div>
        {shownError && <p className="dash-load-error" role="alert">{shownError}</p>}
        {notice && <p className="dash-success" role="status">{notice}</p>}
        {!view && !loadError && <p role="status">Đang tải dữ liệu quản trị…</p>}
        {view && tab === 'faculties' && <>
          <StatCards title="Tổng quan quản trị" hideTitle items={[
            { label: 'Khoa', icon: 'building', tone: 'info', value: numbers.format(view.faculties.length), detail: 'Đơn vị đào tạo trực thuộc' },
            { label: 'Tài khoản', icon: 'person', tone: 'success', value: numbers.format(view.accounts.length), detail: 'Tổng số tài khoản trong hệ thống' },
            { label: 'Chưa có quyền', icon: unassignedCount === 0 ? 'check' : 'alert', tone: unassignedCount === 0 ? 'success' : 'warning', value: numbers.format(unassignedCount), detail: unassignedCount === 0 ? 'Tất cả tài khoản đã có quyền' : 'Tài khoản cần được cấp quyền' },
          ]} />
          <div className="admin-columns">
            <section className="dash-panel" aria-label="Danh sách Khoa">
              <div className="dash-panel-header"><h2>Danh sách Khoa <span className="dash-count">{view.faculties.length}</span></h2></div>
              {view.faculties.length ? <div className="dash-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách Khoa">
                <table className="dash-table admin-faculty-table">
                  <thead><tr>
                    <th scope="col">Khoa</th>
                    <th scope="col" className="dash-num">Tài khoản</th>
                    <th scope="col">Thao tác</th>
                  </tr></thead>
                  <tbody>{view.faculties.map(faculty => <tr key={faculty.id}>
                    <th scope="row"><div className="faculty-name"><span className="entity-icon"><Icon name="building" size={19} /></span><strong>{faculty.name}</strong></div></th>
                    <td className="dash-num">{numbers.format(facultyAccountCounts.get(faculty.id) ?? 0)}</td>
                    <td className="admin-actions-cell"><div className="admin-inline">
                      <button className="dash-button admin-edit" type="button" onClick={() => { setFacultyEdit(faculty); setFacultyName(faculty.name); }} disabled={busy} aria-label={`Sửa ${faculty.name}`}>Sửa</button>
                      <button className="dash-button admin-danger" type="button" onClick={() => {
                        if (window.confirm(`Xóa ${faculty.name}?`)) void mutate(`/faculties/${faculty.id}`, 'DELETE', 'Đã xóa Khoa.', () => {
                          if (facultyEdit?.id === faculty.id) { setFacultyEdit(null); setFacultyName(''); }
                        });
                      }} disabled={busy} aria-label={`Xóa ${faculty.name}`}>Xóa</button>
                    </div></td>
                  </tr>)}</tbody>
                </table>
              </div> : <p className="admin-empty">Chưa có Khoa.</p>}
            </section>
            <form className="dash-panel admin-form" onSubmit={saveFaculty}>
              <h2>{facultyEdit ? 'Sửa tên Khoa' : 'Thêm Khoa'}</h2>
              <label>Tên Khoa<input value={facultyName} onChange={event => setFacultyName(event.target.value)} maxLength={150} minLength={2} required /></label>
              <div className="admin-inline"><button className="dash-button dash-primary" type="submit" disabled={busy}>{facultyEdit ? 'Lưu thay đổi' : 'Thêm Khoa'}</button>
                {facultyEdit && <button className="dash-button" type="button" onClick={() => { setFacultyEdit(null); setFacultyName(''); }}>Hủy</button>}
              </div>
            </form>
          </div>
        </>}
        {view && tab === 'accounts' && <>
          <div className="admin-toolbar">
            <label>Tìm tài khoản<span className="admin-search"><Icon name="search" size={17} /><input type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Tên, tài khoản hoặc email" /></span></label>
            <div className="admin-inline">
              <button className="dash-button" type="button" onClick={() => { setRole('Lecturer'); setAccountMode('grant'); }}>Cấp quyền cho tài khoản có sẵn</button>
              <button className="dash-button dash-primary" type="button" onClick={() => { setRole('Lecturer'); setAccountMode('create'); }}><Icon name="plus" size={16} />Tạo tài khoản</button>
            </div>
          </div>
          {accountMode && <form className="dash-panel admin-form admin-account-form" onSubmit={saveAccount} key={accountMode}>
            <h2>{accountMode === 'create' ? 'Tạo tài khoản' : 'Cấp quyền cho tài khoản có sẵn'}</h2>
            <div className="admin-form-grid">
              {accountMode === 'create' ? <>
                <label>Họ và tên<input name="name" required minLength={2} maxLength={150} /></label>
                <label>Tên đăng nhập<input name="username" autoComplete="off" minLength={3} maxLength={64} required /></label>
                <label>Email VKU<input name="email" type="email" maxLength={254} /></label>
                <label>Mật khẩu ban đầu<input name="password" type="password" autoComplete="new-password" minLength={12} maxLength={128} /></label>
              </> : <label>Tên đăng nhập hoặc email<input name="login" maxLength={254} required /></label>}
              <label>Khoa<select name="facultyId" defaultValue={session.activeAssignment?.facultyId ?? ''} required>
                <option value="" disabled>Chọn Khoa</option>
                {view.faculties.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
              </select></label>
              <label>Vai trò<select name="role" value={role} onChange={event => setRole(event.target.value)}>
                {managedRoles.map(([id, name]) => <option value={id} key={id}>{name}</option>)}
              </select></label>
              {role === 'DepartmentHead' && <label>Bộ môn<input name="department" required minLength={2} maxLength={150} /></label>}
              {role === 'ViceDean' && <label>Mảng phụ trách<select name="portfolio"><option value="training">Đào tạo</option><option value="research">Nghiên cứu</option></select></label>}
            </div>
            {accountMode === 'create' && <p className="admin-hint">Nhập mật khẩu từ 12 ký tự để đăng nhập bằng FMS. Có thể dùng email VKU cho tài khoản chỉ đăng nhập Google.</p>}
            <div className="admin-inline"><button className="dash-button dash-primary" type="submit" disabled={busy}>{accountMode === 'create' ? 'Lưu tài khoản' : 'Cấp quyền'}</button>
              <button className="dash-button" type="button" onClick={() => setAccountMode(null)} disabled={busy}>Đóng</button></div>
          </form>}
          <section className="dash-panel" aria-label="Danh sách tài khoản">
            <div className="dash-panel-header"><h2>Tài khoản <span className="dash-count">{accounts.length}</span></h2></div>
            {accounts.length ? <div className="dash-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách tài khoản">
              <table className="dash-table admin-account-table">
                <thead><tr>
                  <th scope="col">Tài khoản</th>
                  <th scope="col">Email</th>
                  <th scope="col">Vai trò</th>
                </tr></thead>
                <tbody>{accounts.map(account => <tr key={account.id}>
                  <th scope="row"><WorkspaceUser name={account.name} role={account.username} /></th>
                  <td className="admin-email-cell">{account.email ? <span className="admin-email">{account.email}</span> : <span className="admin-muted">Chưa có</span>}</td>
                  <td><ul className="assignment-list">
                    {account.isSuperAdmin && <li><StatusBadge tone="strong">{superAdminLabel}</StatusBadge><span className="assignment-scope">Toàn trường</span></li>}
                    {[...account.assignments].sort((a, b) => compareRoles(a.role, b.role)).map(assignment => <li key={assignment.id}>
                      <StatusBadge tone={roleBadgeTone(assignment.role)}>{roleLabels[assignment.role]}</StatusBadge>
                      <span className="assignment-scope">{assignment.facultyName}{assignment.department ? ` · ${assignment.department}` : assignment.portfolio ? ` · ${assignment.portfolio === 'training' ? 'Đào tạo' : 'Nghiên cứu'}` : ''}</span>
                      {(globalAdmin || delegated.includes(assignment.role)) && <button className="dash-button admin-danger" type="button" disabled={busy}
                        aria-label={`Thu hồi ${roleLabels[assignment.role]} của ${account.name} tại ${assignment.facultyName}`} onClick={() => {
                          if (window.confirm(`Thu hồi quyền ${roleLabels[assignment.role]} của ${account.name} tại ${assignment.facultyName}?`))
                            void mutate(`/assignments/${assignment.id}`, 'DELETE', 'Đã thu hồi quyền.');
                        }}>Thu hồi</button>}
                    </li>)}
                    {!account.isSuperAdmin && !account.assignments.length && <li><StatusBadge tone="warning">Chưa có quyền</StatusBadge></li>}
                  </ul></td>
                </tr>)}</tbody>
              </table>
            </div> : <p className="admin-empty">Không có tài khoản phù hợp.</p>}
          </section>
        </>}
      </main>
  </WorkspaceFrame>;
}
