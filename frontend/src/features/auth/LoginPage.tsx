import { useState } from 'react';
import type { FormEvent } from 'react';
import { Icon } from '../../shared/Icons';

function GoogleMark() {
  return <svg width="18" height="18" viewBox="0 0 48 48" aria-hidden="true">
    <path fill="#4285F4" d="M43.6 24.5c0-1.4-.1-2.8-.4-4.1H24v7.8h11a9.4 9.4 0 0 1-4.1 6.2v5h6.6c3.9-3.6 6.1-8.8 6.1-14.9Z" />
    <path fill="#34A853" d="M24 44c5.5 0 10.1-1.8 13.5-4.9l-6.6-5a12.3 12.3 0 0 1-18.1-6.5H6v5.2A20 20 0 0 0 24 44Z" />
    <path fill="#FBBC05" d="M12.8 27.6a12 12 0 0 1 0-7.2v-5.2H6a20 20 0 0 0 0 17.6l6.8-5.2Z" />
    <path fill="#EA4335" d="M24 12a11 11 0 0 1 7.8 3l5.8-5.8A19 19 0 0 0 24 4 20 20 0 0 0 6 15.2l6.8 5.2C14.4 15.5 18.8 12 24 12Z" />
  </svg>;
}

export function LoginPage({ ready, passwordEnabled, ssoEnabled, demo, busy, error, onPassword, onSignIn, onDemo, onPreview, onRetry, offline }: {
  ready: boolean; passwordEnabled: boolean; ssoEnabled: boolean; demo: boolean; busy: boolean; error: string; offline: boolean;
  onPassword: (login: string, password: string) => void; onSignIn: () => void; onDemo: () => void; onPreview?: () => void; onRetry: () => void;
}) {
  const [showPassword, setShowPassword] = useState(false);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    onPassword(String(data.get('login') ?? ''), String(data.get('password') ?? ''));
  }

  return (
    <main className="login-layout" id="main-content">
      <aside className="campus" aria-labelledby="portal-name">
        <div className="campus-image" />
        <div className="campus-content">
          <p id="portal-name" className="portal-name">Hệ thống<br className="campus-title-break" /> quản lý Khoa</p>
          <p className="portal-description">Không gian làm việc của giảng viên, giáo vụ và Ban Chủ nhiệm Khoa.</p>
        </div>
      </aside>

      <section className="access" aria-labelledby="login-heading">
        <div className="access-inner">
          <div className="access-body">
            <h1 id="login-heading">Đăng nhập</h1>
            <p className="access-intro">Sử dụng tài khoản FMS hoặc email Google do VKU cấp.</p>

            <form className="sign-in-form" onSubmit={submit}>
              <label htmlFor="fms-login">Tên đăng nhập hoặc email</label>
              <div className="login-field"><Icon name="person" size={19} /><input id="fms-login" name="login" placeholder="Nhập tên đăng nhập hoặc email" autoComplete="username" autoCapitalize="none" spellCheck={false} maxLength={254} required /></div>
              <label htmlFor="fms-password">Mật khẩu</label>
              <div className="login-field password-field">
                <Icon name="lock" size={18} />
                <input id="fms-password" name="password" type={showPassword ? 'text' : 'password'} placeholder="Nhập mật khẩu" autoComplete="current-password" maxLength={128} required />
                <button type="button" aria-pressed={showPassword} aria-controls="fms-password" onClick={() => setShowPassword(value => !value)}>{showPassword ? 'Ẩn' : 'Hiện'}</button>
              </div>
              {error && <div className="auth-error" role="alert">
                {error}{offline && <button type="button" onClick={onRetry}>Thử lại</button>}
              </div>}
              <button className="primary-action" type="submit" disabled={!passwordEnabled || busy}>
                <span>{busy ? 'Đang xử lý…' : 'Đăng nhập'}</span><Icon name="arrow" size={19} />
              </button>
            </form>
            {ready && !passwordEnabled && !error && <p className="auth-caption">Đăng nhập bằng mật khẩu cần kết nối cơ sở dữ liệu.</p>}
            <div className="login-divider"><span>hoặc</span></div>
            <button className="google-action" type="button" onClick={onSignIn} disabled={!ssoEnabled || busy}>
              <GoogleMark />Đăng nhập bằng Google
            </button>
            {ready && !ssoEnabled && <p className="auth-caption">Google SSO chưa được cấu hình.</p>}

            {(demo || onPreview) && <div className="login-samples">
              {demo && <button type="button" onClick={onDemo} disabled={busy}>Trải nghiệm bản demo</button>}
              {onPreview && <button type="button" onClick={onPreview} disabled={busy}>Xem trước bảng điều hành</button>}
            </div>}
          </div>
          <footer className="support">
            <Icon name="help" size={17} /><p>Cần hỗ trợ? Liên hệ bộ phận CNTT của Trường.</p>
          </footer>
        </div>
      </section>
    </main>
  );
}
