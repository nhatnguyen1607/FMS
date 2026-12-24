import { lazy, Suspense, useEffect, useState } from 'react';
import { changeScope, changeSession, getAuthOptions, getSession, signIn, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions, Session } from '../features/auth/auth-api';
import { AdministrationPage } from '../features/auth/AdministrationPage';
import { LoginPage } from '../features/auth/LoginPage';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { dashboardHttpGateway } from '../features/dashboard/dashboard-api';
import { Icon } from '../shared/Icons';
import { compareRoles, roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';

const previewPath = '/dashboard-preview';
const PreviewDashboard = import.meta.env.DEV ? lazy(() => import('../features/dashboard/DashboardPreview')) : null;

const portalUrl = 'https://daotao.vku.udn.vn/';
const ssoErrors = {
  sso: 'Không thể xác thực tài khoản Google VKU. Hãy kiểm tra tài khoản hoặc thử lại.',
  unavailable: 'Google SSO chưa được cấu hình cho FMS.',
  access: 'Email VKU này chưa được cấp quyền FMS. Hãy liên hệ Trưởng khoa hoặc Admin IT.',
};

function getSsoError() {
  const code = new URLSearchParams(window.location.search).get('error');
  return code === 'sso' || code === 'unavailable' || code === 'access' ? ssoErrors[code] : '';
}

export function App() {
  const [options, setOptions] = useState<AuthOptions | null>(null);
  const [session, setSession] = useState<Session | null>(null);
  const [busy, setBusy] = useState(false);
  const [offline, setOffline] = useState(false);
  const [retry, setRetry] = useState(0);
  const [error, setError] = useState(getSsoError);
  const [preview, setPreview] = useState(() => import.meta.env.DEV && window.location.pathname === previewPath);
  const [manageAccounts, setManageAccounts] = useState(window.location.pathname === '/administration');
  const canManage = session?.activeAssignment?.role === 'Dean';
  const inAdministration = !!session && (session.isSuperAdmin || (canManage && manageAccounts));

  useEffect(() => {
    if (preview) return;
    const controller = new AbortController();
    Promise.all([getAuthOptions(controller.signal), getSession(controller.signal)])
      .then(([nextOptions, nextSession]) => {
        if (controller.signal.aborted) return;
        setOptions(nextOptions);
        setSession(nextSession);
        setOffline(false);
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setOffline(true);
        setError('Không thể kết nối với máy chủ FMS. Hãy kiểm tra kết nối và thử lại.');
      });
    return () => controller.abort();
  }, [retry, preview]);

  useEffect(() => {
    const isPreview = import.meta.env.DEV && preview;
    document.title = `${isPreview ? 'Xem trước bảng điều hành' : session ? 'Trang làm việc' : 'Đăng nhập'} · FMS VKU`;
    if (!options && !isPreview) return;
    const path = isPreview ? previewPath : inAdministration ? '/administration' : session ? '/dashboard' : '/login';
    if (window.location.pathname !== path || window.location.search) window.history.replaceState(null, '', path);
  }, [options, session, preview, inAdministration]);

  async function onPassword(login: string, password: string) {
    setError('');
    setBusy(true);
    try {
      const next = await signIn(login, password);
      setManageAccounts(false);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể đăng nhập. Vui lòng thử lại.');
    } finally { setBusy(false); }
  }

  async function onScope(id: string) {
    setError('');
    setBusy(true);
    try {
      const next = await changeScope(id);
      setManageAccounts(false);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể chuyển phạm vi.');
    } finally { setBusy(false); }
  }

  async function onSessionAction(action: 'demo' | 'logout') {
    setError('');
    setBusy(true);
    try {
      await changeSession(action);
      const nextSession = action === 'demo' ? await getSession() : null;
      if (action === 'demo' && !nextSession) throw new Error('Demo session not established.');
      setSession(nextSession);
      setManageAccounts(false);
    } catch {
      setError(action === 'demo' ? 'Không thể mở bản demo. Vui lòng thử lại.' : 'Không thể đăng xuất. Vui lòng thử lại.');
    } finally {
      setBusy(false);
    }
  }

  const contextKey = `${session?.id}:${session?.activeAssignment?.id ?? ''}`;
  const assignmentPicker = session && session.assignments?.length > 1 && <label className="dash-role-select real-scope">
    <span>Phạm vi làm việc</span>
    <select value={session.activeAssignment?.id ?? ''} onChange={event => void onScope(event.target.value)} disabled={busy}>
      {[...session.assignments].sort((a, b) => compareRoles(a.role, b.role)).map(grant => <option value={grant.id} key={grant.id}>{roleLabels[grant.role]} · {grant.facultyName}</option>)}
    </select>
  </label>;
  const onManage = canManage ? () => { setError(''); setManageAccounts(true); } : undefined;

  if (session && inAdministration && !preview) {
    return <AdministrationPage key={contextKey} session={session} onExit={() => void onSessionAction('logout')}
      onBack={session.isSuperAdmin ? undefined : () => { setError(''); setManageAccounts(false); }} exitDisabled={busy} sessionError={error} />;
  }

  if (PreviewDashboard && (preview || session?.isDemo)) {
    return <Suspense fallback={<main className="workspace" role="status">Đang mở bảng điều hành…</main>}>
      {preview ? <PreviewDashboard onExit={() => {
        window.history.replaceState(null, '', '/login');
        setError('');
        setPreview(false);
      }} /> : <PreviewDashboard key={contextKey} session={session ?? undefined} onExit={() => void onSessionAction('logout')} exitDisabled={busy} sessionError={error}
        accountControls={assignmentPicker} onManage={onManage} />}
    </Suspense>;
  }

  if (session) {
    const role = session.roles.find(value => Object.hasOwn(roleLabels, value)) as Role | undefined;
    return <DashboardPage key={contextKey} gateway={dashboardHttpGateway} userName={session.name} role={role} onExit={() => void onSessionAction('logout')} exitDisabled={busy} sessionError={error}
      accountControls={assignmentPicker} onManage={onManage} />;
  }

  return (
    <div className="app-shell">
      <header className="site-header">
        <img className="site-banner" src="/fms-vku-banner.webp" width="1440" height="480"
          alt="Đại học Đà Nẵng, Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn, Hệ thống quản lý Khoa" />
        <div className="university">
          <span className="logo-frame"><img src="/vku-logo.png" alt="VKU" width="66" height="49" /></span>
          <div className="university-name"><span>Đại học Việt – Hàn</span><strong>Hệ thống quản lý Khoa</strong></div>
        </div>
        <a className="portal-link" href={portalUrl} target="_blank" rel="noreferrer" aria-label="Cổng thông tin đào tạo">
          <span className="portal-link-full">Cổng thông tin đào tạo</span><span className="portal-link-short">Cổng đào tạo</span><Icon name="external" size={17} />
        </a>
      </header>

      <LoginPage ready={options !== null} passwordEnabled={options?.passwordEnabled ?? false} ssoEnabled={options?.ssoEnabled ?? false}
        demo={options?.demoEnabled ?? false} busy={busy} error={error} offline={offline} onPassword={(login, password) => void onPassword(login, password)}
        onSignIn={() => options?.ssoEnabled ? window.location.assign(ssoUrl) : setError(ssoErrors.unavailable)}
        onDemo={() => void onSessionAction('demo')}
        onPreview={import.meta.env.DEV ? () => setPreview(true) : undefined}
        onRetry={() => { setOffline(false); setError(''); setRetry(value => value + 1); }} />

      <footer className="site-footer"><span>Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn</span><span>Hệ thống quản lý Khoa · VKU</span></footer>
    </div>
  );
}
