import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Icon } from '../../shared/Icons';
import { WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { roleLabels } from '../dashboard/dashboard-api';
import { appRequest } from './auth-api';
import type { Assignment, Session } from './auth-api';
import './administration.css';

type Faculty = { id: string; name: string };
type Account = { id: string; username: string; name: string; email: string | null; isSuperAdmin: boolean; assignments: Assignment[] };
type Overview = { faculties: Faculty[]; accounts: Account[] };
const api = '/api/v1/administration';
const delegated = ['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'];

export function AdministrationPage({ session, onExit, onBack, exitDisabled, sessionError }: {
  session: Session; onExit: () => void; onBack?: () => void; exitDisabled: boolean; sessionError: string;
}) {
  const { isSuperAdmin: globalAdmin } = session;
  const [tab, setTab] = useState<'faculties' | 'accounts'>(globalAdmin ? 'faculties' : 'accounts');
  const [view, setView] = useState<Overview | null>(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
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
      if (!controller.signal.aborted) setError(reason.message);
    });
    return () => controller.abort();
  }, []);

  async function mutate(path: string, method: string, success: string, after?: () => void, body?: unknown) {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await appRequest(`${api}${path}`, method, body);
      setNotice(success);
      after?.();
      setView(await appRequest<Overview>(`${api}/overview`, 'GET'));
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể lưu thay đổi.');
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

  const heading = tab === 'faculties' ? 'Quản lý Khoa' : 'Quản lý tài khoản';
  const term = search.trim().toLocaleLowerCase('vi-VN');
  const accounts = view?.accounts.filter(account => [account.name, account.username, account.email ?? ''].some(value => value.toLocaleLowerCase('vi-VN').includes(term))) ?? [];

  return <WorkspaceFrame className="administration" navigationLabel="Quản trị" navigation={<>
        {onBack && <button type="button" onClick={onBack}><Icon name="dashboard" size={19} />Bảng điều hành</button>}
        {globalAdmin && <button type="button" aria-current={tab === 'faculties' ? 'page' : undefined} onClick={() => setTab('faculties')}><Icon name="building" size={19} />Các Khoa</button>}
        <button type="button" aria-current={tab === 'accounts' ? 'page' : undefined} onClick={() => setTab('accounts')}><Icon name="shield" size={19} />Tài khoản và quyền</button>
      </>} context={globalAdmin ? 'Quản trị toàn trường' : session.activeAssignment?.facultyName}
    account={<WorkspaceUser name={session.name} role={globalAdmin ? 'Super Admin' : 'Trưởng khoa'} />}
    onExit={onExit} exitDisabled={exitDisabled}>
      <main className="dash-main" id="main-content" tabIndex={-1}>
        <div className="dash-page-heading"><div><h1>{heading}</h1><p>{tab === 'faculties' ? 'Danh mục các Khoa của VKU' : session.activeAssignment?.facultyName ?? 'Toàn trường'}</p></div></div>
        {(error || sessionError) && <p className="dash-load-error" role="alert">{error || sessionError}</p>}
        {notice && <p className="dash-success" role="status">{notice}</p>}
        {!view && !error && <p role="status">Đang tải dữ liệu quản trị…</p>}
        {view && tab === 'faculties' && <div className="admin-columns">
          <section className="dash-panel admin-panel" aria-label="Danh sách Khoa">
            <h2>Danh sách Khoa <span className="dash-count">{view.faculties.length}</span></h2>
            <ul className="faculty-list">{view.faculties.map(faculty => <li key={faculty.id}>
              <div className="faculty-name"><span className="entity-icon"><Icon name="building" size={19} /></span><strong>{faculty.name}</strong></div><div className="admin-inline">
                <button className="dash-button" type="button" onClick={() => { setFacultyEdit(faculty); setFacultyName(faculty.name); }} disabled={busy} aria-label={`Sửa ${faculty.name}`}>Sửa</button>
                <button className="dash-button admin-danger" type="button" onClick={() => {
                  if (window.confirm(`Xóa ${faculty.name}?`)) void mutate(`/faculties/${faculty.id}`, 'DELETE', 'Đã xóa Khoa.', () => {
                    if (facultyEdit?.id === faculty.id) { setFacultyEdit(null); setFacultyName(''); }
                  });
                }} disabled={busy} aria-label={`Xóa ${faculty.name}`}>Xóa</button>
              </div>
            </li>)}</ul>
            {view.faculties.length === 0 && <p>Chưa có Khoa.</p>}
          </section>
          <form className="dash-panel admin-panel admin-form" onSubmit={saveFaculty}>
            <h2>{facultyEdit ? 'Sửa tên Khoa' : 'Thêm Khoa'}</h2>
            <label>Tên Khoa<input value={facultyName} onChange={event => setFacultyName(event.target.value)} maxLength={150} minLength={2} required /></label>
            <div className="admin-inline"><button className="dash-button dash-primary" type="submit" disabled={busy}>{facultyEdit ? 'Lưu thay đổi' : 'Thêm Khoa'}</button>
              {facultyEdit && <button className="dash-button" type="button" onClick={() => { setFacultyEdit(null); setFacultyName(''); }}>Hủy</button>}
            </div>
          </form>
        </div>}
        {view && tab === 'accounts' && <>
          <div className="admin-toolbar">
            <label>Tìm tài khoản<span className="admin-search"><Icon name="search" size={17} /><input type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Tên, tài khoản hoặc email" /></span></label>
            <div className="admin-inline">
              <button className="dash-button" type="button" onClick={() => { setRole('Lecturer'); setAccountMode('grant'); }}>Cấp quyền cho tài khoản có sẵn</button>
              <button className="dash-button dash-primary" type="button" onClick={() => { setRole('Lecturer'); setAccountMode('create'); }}><Icon name="plus" size={16} />Tạo tài khoản</button>
            </div>
          </div>
          {accountMode && <form className="dash-panel admin-panel admin-form admin-account-form" onSubmit={saveAccount} key={accountMode}>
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
          <section className="dash-panel admin-panel" aria-label="Danh sách tài khoản">
            <h2>Tài khoản <span className="dash-count">{accounts.length}</span></h2>
            <ul className="account-list">{accounts.map(account => <li key={account.id}>
              <div className="account-identity"><WorkspaceUser name={account.name} role={`${account.username}${account.email ? ` · ${account.email}` : ''}`} /></div>
              <ul className="assignment-list">
                {account.isSuperAdmin && <li><div><strong>Super Admin</strong><small>Toàn trường</small></div></li>}
                {account.assignments.map(assignment => <li key={assignment.id}>
                  <div><strong>{roleLabels[assignment.role]}</strong><small>{assignment.facultyName}{assignment.department ? ` · ${assignment.department}` : assignment.portfolio ? ` · ${assignment.portfolio === 'training' ? 'Đào tạo' : 'Nghiên cứu'}` : ''}</small></div>
                  {(globalAdmin || delegated.includes(assignment.role)) && <button className="dash-button admin-danger" type="button" disabled={busy}
                    aria-label={`Thu hồi ${roleLabels[assignment.role]} của ${account.name} tại ${assignment.facultyName}`} onClick={() => {
                      if (window.confirm(`Thu hồi quyền ${roleLabels[assignment.role]} của ${account.name} tại ${assignment.facultyName}?`))
                        void mutate(`/assignments/${assignment.id}`, 'DELETE', 'Đã thu hồi quyền.');
                    }}>Thu hồi</button>}
                </li>)}
                {!account.isSuperAdmin && !account.assignments.length && <li><small>Chưa có quyền</small></li>}
              </ul>
            </li>)}</ul>
            {!accounts.length && <p>Không có tài khoản phù hợp.</p>}
          </section>
        </>}
      </main>
  </WorkspaceFrame>;
}
