import { useEffect, useRef, useState } from 'react';
import { AdministrationPage } from '../features/auth/administration/AdministrationPage';
import { changeScope, formatAssignmentScope, getAuthOptions, getSession, logout, signInSample, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions, Session } from '../features/auth/auth-api';
import { LoginPage } from '../features/auth/LoginPage';
import { ProfilePage } from '../features/auth/ProfilePage';
import { Icon } from '../shared/Icons';
import { compareRoles, roleLabels } from '../shared/roles';
import { WorkspaceNavGroup } from '../shared/WorkspaceFrame';
import { menuFor, resolveAdminTab } from './navigation';
import type { Screen } from './navigation';

type AppRoute = 'administration' | 'profile';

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

function readRoute(): AppRoute {
  return window.location.pathname === '/profile' ? 'profile' : 'administration';
}

function readRequestedTab(): unknown {
  return window.history.state?.tab;
}

export function App() {
  const [options, setOptions] = useState<AuthOptions | null>(null);
  const [session, setSession] = useState<Session | null>(null);
  const [route, setRoute] = useState<AppRoute>(readRoute);
  const [requestedTab, setRequestedTab] = useState<unknown>(readRequestedTab);
  const [busy, setBusy] = useState(false);
  const [offline, setOffline] = useState(false);
  const [retry, setRetry] = useState(0);
  const [error, setError] = useState(getSsoError);
  const sessionVersion = useRef(0);
  const focusAfterRoute = useRef(false);

  const adminTab = session ? resolveAdminTab(session.activeAssignment.role, requestedTab) : null;
  const shownTab = route === 'administration' ? adminTab : null;
  const showingAdmin = shownTab !== null;
  const shownScreen: Screen = shownTab ?? 'profile';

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
    const onPopState = () => {
      focusAfterRoute.current = true;
      setRoute(readRoute());
      setRequestedTab(readRequestedTab());
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  useEffect(() => {
    if (!focusAfterRoute.current) return;
    focusAfterRoute.current = false;
    document.getElementById('main-content')?.focus();
  }, [route]);

  useEffect(() => {
    document.title = `${showingAdmin ? 'Quản trị' : session ? 'Thông tin tài khoản' : 'Đăng nhập'} · FMS VKU`;
    if (!options) return;
    const path = showingAdmin ? '/administration' : session ? '/profile' : '/login';
    if (window.location.pathname !== path || window.location.search) window.history.replaceState(null, '', path);
  }, [options, session, showingAdmin]);

  function navigate(screen: Screen) {
    if (screen === shownScreen) return;
    const nextRoute: AppRoute = screen === 'profile' ? 'profile' : 'administration';
    const nextTab = screen === 'profile' ? adminTab : screen;
    focusAfterRoute.current = nextRoute !== route;
    setRequestedTab(nextTab);
    setRoute(nextRoute);
    window.history.pushState({ tab: nextTab }, '', `/${nextRoute}`);
  }

  async function onSample(code: string) {
    setError('');
    setBusy(true);
    try {
      const next = await signInSample(code);
      setSession(next);
      setRequestedTab(null);
      setRoute(resolveAdminTab(next.activeAssignment.role, null) ? 'administration' : 'profile');
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể đăng nhập bằng tài khoản mẫu. Vui lòng thử lại.');
    } finally { setBusy(false); }
  }

  async function onScope(id: string) {
    setError('');
    setBusy(true);
    sessionVersion.current += 1;
    try {
      const next = await changeScope(id);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể chuyển phạm vi.');
    } finally { setBusy(false); }
  }

  async function reloadSession() {
    const version = sessionVersion.current;
    try {
      const next = await getSession();
      if (version === sessionVersion.current) setSession(next);
    } catch {
      setError('Không thể cập nhật quyền của bạn. Hãy tải lại trang.');
    }
  }

  async function onLogout() {
    setError('');
    setBusy(true);
    sessionVersion.current += 1;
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

  const navigation = session && menuFor(session.activeAssignment.role).map(({ label, items }) => (
    <WorkspaceNavGroup label={label} key={label}>
      {items.map(item => <button type="button" key={item.screen} aria-current={item.screen === shownScreen ? 'page' : undefined} onClick={() => navigate(item.screen)}>
        <Icon name={item.icon} size={19} />{item.label}
      </button>)}
    </WorkspaceNavGroup>
  ));

  if (session && shownTab) {
    return <AdministrationPage key={contextKey} session={session} tab={shownTab}
      navigation={navigation} navigationLabel="Quản trị"
      onExit={() => void onLogout()} exitDisabled={busy} sessionError={error}
      accountControls={assignmentPicker} onOwnRightsChange={reloadSession} />;
  }

  if (session) {
    return <ProfilePage key={contextKey} session={session}
      navigation={navigation} navigationLabel={adminTab ? 'Quản trị' : 'Cá nhân'}
      onExit={() => void onLogout()} exitDisabled={busy} sessionError={error}
      accountControls={assignmentPicker} />;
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
