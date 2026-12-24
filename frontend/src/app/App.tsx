import { useEffect, useState } from 'react';
import { AdministrationPage } from '../features/auth/AdministrationPage';
import { changeScope, formatAssignmentScope, getAuthOptions, getSession, logout, signInSample, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions, Session } from '../features/auth/auth-api';
import { LoginPage } from '../features/auth/LoginPage';
import { ProfilePage } from '../features/auth/ProfilePage';
import { Icon } from '../shared/Icons';
import { compareRoles, roleLabels } from '../shared/roles';

const portalUrl = 'https://daotao.vku.udn.vn/';
const ssoErrors = {
  sso: 'Không thể xác thực tài khoản Google VKU. Hãy kiểm tra tài khoản hoặc thử lại.',
  unavailable: 'Google SSO chưa được cấu hình cho FMS.',
  access: 'Tài khoản đã được ghi nhận nhưng chưa có quyền. Hãy liên hệ Trưởng khoa hoặc Admin IT để được cấp quyền.',
  blocked: 'Tài khoản đã bị khóa. Hãy liên hệ Admin IT.',
};

function getSsoError() {
  const code = new URLSearchParams(window.location.search).get('error');
  return code === 'sso' || code === 'unavailable' || code === 'access' || code === 'blocked' ? ssoErrors[code] : '';
}

export function App() {
  const [options, setOptions] = useState<AuthOptions | null>(null);
  const [session, setSession] = useState<Session | null>(null);
  const [busy, setBusy] = useState(false);
  const [offline, setOffline] = useState(false);
  const [retry, setRetry] = useState(0);
  const [error, setError] = useState(getSsoError);

  const isAdminScreen = !!session && (session.activeAssignment.role === 'Admin' || session.activeAssignment.role === 'Dean');

  useEffect(() => {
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
  }, [retry]);

  useEffect(() => {
    document.title = `${isAdminScreen ? 'Quản trị' : session ? 'Thông tin tài khoản' : 'Đăng nhập'} · FMS VKU`;
    if (!options) return;
    const path = isAdminScreen ? '/administration' : session ? '/profile' : '/login';
    if (window.location.pathname !== path || window.location.search) window.history.replaceState(null, '', path);
  }, [options, session, isAdminScreen]);

  async function onSample(code: string) {
    setError('');
    setBusy(true);
    try {
      const next = await signInSample(code);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể đăng nhập bằng tài khoản mẫu. Vui lòng thử lại.');
    } finally { setBusy(false); }
  }

  async function onScope(id: string) {
    setError('');
    setBusy(true);
    try {
      const next = await changeScope(id);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể chuyển phạm vi.');
    } finally { setBusy(false); }
  }

  async function reloadSession() {
    try {
      setSession(await getSession());
    } catch {
      setError('Không thể cập nhật quyền của bạn. Hãy tải lại trang.');
    }
  }

  async function onLogout() {
    setError('');
    setBusy(true);
    try {
      await logout();
      setSession(null);
    } catch {
      setError('Không thể đăng xuất. Vui lòng thử lại.');
    } finally {
      setBusy(false);
    }
  }

  const contextKey = `${session?.id}:${session?.activeAssignment.id ?? ''}`;
  const assignmentPicker = session && session.assignments.length > 1 && <label className="workspace-role-select real-scope">
    <span>Phạm vi làm việc</span>
    <select value={session.activeAssignment.id} onChange={event => void onScope(event.target.value)} disabled={busy}>
      {[...session.assignments].sort((a, b) => compareRoles(a.role, b.role)).map(grant => (
        <option value={grant.id} key={grant.id}>{roleLabels[grant.role]} · {formatAssignmentScope(grant)}</option>
      ))}
    </select>
  </label>;

  if (session && isAdminScreen) {
    return <AdministrationPage key={contextKey} session={session} onExit={() => void onLogout()}
      exitDisabled={busy} sessionError={error} accountControls={assignmentPicker} onOwnRightsChange={reloadSession} />;
  }

  if (session) {
    return <ProfilePage key={contextKey} session={session} onExit={() => void onLogout()}
      exitDisabled={busy} sessionError={error} accountControls={assignmentPicker} />;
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

      <LoginPage
        ready={options !== null}
        ssoEnabled={options?.ssoEnabled ?? false}
        samples={options?.samples ?? []}
        busy={busy}
        error={error}
        offline={offline}
        onSignIn={() => options?.ssoEnabled ? window.location.assign(ssoUrl) : setError(ssoErrors.unavailable)}
        onSample={code => void onSample(code)}
        onRetry={() => { setOffline(false); setError(''); setRetry(value => value + 1); }} />

      <footer className="site-footer"><span>Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn</span><span>Hệ thống quản lý Khoa · VKU</span></footer>
    </div>
  );
}
