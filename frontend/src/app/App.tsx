import { useEffect, useState } from 'react';
import { changeSession, getAuthOptions, getSession, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions, Session } from '../features/auth/auth-api';
import { LoginPage } from '../features/auth/LoginPage';
import { Icon } from '../shared/Icons';

const roleLabels: Record<string, string> = {
  Dean: 'Trưởng khoa', ViceDean: 'Phó Trưởng khoa', DepartmentHead: 'Trưởng Bộ môn',
  Lecturer: 'Giảng viên', Secretary: 'Giáo vụ / Thư ký', Admin: 'Quản trị viên',
};

const portalUrl = 'https://daotao.vku.udn.vn/';
const ssoErrors = {
  sso: 'Không thể đăng nhập qua SSO. Hãy thử lại hoặc liên hệ bộ phận CNTT để kiểm tra quyền FMS.',
  unavailable: 'SSO của Trường chưa được cấu hình cho hệ thống này.',
};

function getSsoError() {
  const code = new URLSearchParams(window.location.search).get('error');
  return code === 'sso' || code === 'unavailable' ? ssoErrors[code] : '';
}

export function App() {
  const [options, setOptions] = useState<AuthOptions | null>(null);
  const [session, setSession] = useState<Session | null>(null);
  const [busy, setBusy] = useState(false);
  const [offline, setOffline] = useState(false);
  const [retry, setRetry] = useState(0);
  const [error, setError] = useState(getSsoError);

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([getAuthOptions(controller.signal), getSession(controller.signal)])
      .then(([nextOptions, nextSession]) => {
        setOptions(nextOptions);
        setSession(nextSession);
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setOffline(true);
        setError('Không thể kết nối với máy chủ FMS. Hãy kiểm tra kết nối và thử lại.');
      });
    return () => controller.abort();
  }, [retry]);

  useEffect(() => {
    if (!options) return;
    document.title = `${session ? 'Trang làm việc' : 'Đăng nhập'} · FMS VKU`;
    const path = session ? '/dashboard' : '/login';
    if (window.location.pathname !== path || window.location.search) window.history.replaceState(null, '', path);
  }, [options, session]);

  async function onSessionAction(action: 'demo' | 'logout') {
    setError('');
    setBusy(true);
    try {
      await changeSession(action);
      const nextSession = action === 'demo' ? await getSession() : null;
      if (action === 'demo' && !nextSession) throw new Error('Demo session not established.');
      setSession(nextSession);
    } catch {
      setError(action === 'demo' ? 'Không thể mở bản demo. Vui lòng thử lại.' : 'Không thể đăng xuất. Vui lòng thử lại.');
    } finally {
      setBusy(false);
    }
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

      {session ? <main className="workspace" id="main-content">
        <section className="workspace-inner">
          <div className="access-symbol"><Icon name="shield" size={25} /></div>
          <h1>Xin chào, {session.name}</h1>
          <p>{session.roles.map(role => roleLabels[role] ?? role).join(' · ')}{session.isDemo && ' · Tài khoản demo'}</p>
          <p>Phiên đăng nhập của bạn đã được xác thực. Các phân hệ nghiệp vụ sẽ được bổ sung vào trang làm việc này.</p>
          <button type="button" className="primary-action workspace-logout" onClick={() => void onSessionAction('logout')} disabled={busy}>{busy ? 'Đang đăng xuất…' : 'Đăng xuất'}</button>
          {error && <div className="auth-error" role="alert">{error}</div>}
        </section>
      </main> : <LoginPage ready={options !== null} demo={options?.demoEnabled ?? false} busy={busy} error={error} offline={offline}
        onSignIn={() => options?.ssoEnabled ? window.location.assign(ssoUrl) : setError(ssoErrors.unavailable)}
        onDemo={() => void onSessionAction('demo')}
        onRetry={() => { setOffline(false); setError(''); setRetry(value => value + 1); }} />}

      <footer className="site-footer"><span>Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn</span><span>Hệ thống quản lý Khoa · VKU</span></footer>
    </div>
  );
}
