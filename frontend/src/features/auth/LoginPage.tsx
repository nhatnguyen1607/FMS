import { Icon } from '../../shared/Icons';

export function LoginPage({ ready, demo, busy, error, onSignIn, onDemo, onRetry, offline }: {
  ready: boolean; demo: boolean; busy: boolean; error: string; offline: boolean;
  onSignIn: () => void; onDemo: () => void; onRetry: () => void;
}) {
  return (
    <main className="login-layout" id="main-content">
      <aside className="campus" aria-labelledby="portal-name">
        <div className="campus-image" />
        <div className="campus-content">
          <p id="portal-name" className="portal-name">Hệ thống<br className="campus-title-break" /> quản lý Khoa</p>
          <p className="portal-description">Dành cho giảng viên, giáo vụ và Ban Chủ nhiệm Khoa.</p>
        </div>
      </aside>

      <section className="access" aria-labelledby="login-heading">
        <div className="access-inner">
          <div className="access-body">
            <h1 id="login-heading">Đăng nhập</h1>
            <p className="access-intro">Sử dụng tài khoản do Nhà trường cấp để truy cập hệ thống FMS.</p>

            <button className="primary-action" type="button" onClick={onSignIn} disabled={!ready || busy}>
              <Icon name="lock" size={18} />
              <span>Đăng nhập bằng tài khoản VKU</span>
              <Icon name="arrow" size={20} />
            </button>
            {!error && <p className="auth-caption" role="status">
              {ready ? 'Xác thực qua hệ thống SSO của Trường.' : 'Đang kết nối với hệ thống FMS…'}
            </p>}
            {error && <div className="auth-error" role="alert">
              {error}{offline && <button type="button" onClick={onRetry}>Thử lại</button>}
            </div>}
            {demo && <button className="demo-action" type="button" onClick={onDemo} disabled={busy}>
              {busy ? 'Đang mở bản demo…' : 'Trải nghiệm bản demo'}
            </button>}
          </div>
          <div className="support">
            <Icon name="help" size={19} />
            <div><p>Gặp sự cố đăng nhập?</p><span>Liên hệ bộ phận CNTT của Trường để được hỗ trợ.</span></div>
          </div>
        </div>
      </section>
    </main>
  );
}
