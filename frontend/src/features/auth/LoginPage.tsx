import { useState } from 'react';
import type { FormEvent } from 'react';
import { Icon } from '../../shared/Icons';
import type { SampleAccount } from './auth-api';

function GoogleMark() {
  return <svg width="18" height="18" viewBox="0 0 48 48" aria-hidden="true">
    <path fill="#4285F4" d="M43.6 24.5c0-1.4-.1-2.8-.4-4.1H24v7.8h11a9.4 9.4 0 0 1-4.1 6.2v5h6.6c3.9-3.6 6.1-8.8 6.1-14.9Z" />
    <path fill="#34A853" d="M24 44c5.5 0 10.1-1.8 13.5-4.9l-6.6-5a12.3 12.3 0 0 1-18.1-6.5H6v5.2A20 20 0 0 0 24 44Z" />
    <path fill="#FBBC05" d="M12.8 27.6a12 12 0 0 1 0-7.2v-5.2H6a20 20 0 0 0 0 17.6l6.8-5.2Z" />
    <path fill="#EA4335" d="M24 12a11 11 0 0 1 7.8 3l5.8-5.8A19 19 0 0 0 24 4 20 20 0 0 0 6 15.2l6.8 5.2C14.4 15.5 18.8 12 24 12Z" />
  </svg>;
}

export function LoginPage({ ready, ssoEnabled, samples, busy, error, offline, onSignIn, onSample, onRetry }: {
  ready: boolean; ssoEnabled: boolean; samples: SampleAccount[]; busy: boolean; error: string; offline: boolean;
  onSignIn: () => void; onSample: (code: string) => void; onRetry: () => void;
}) {
  const [sampleCode, setSampleCode] = useState('');
  const selectedSample = samples.some(sample => sample.code === sampleCode) ? sampleCode : (samples[0]?.code ?? '');

  function submitSample(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (selectedSample) onSample(selectedSample);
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
            <p className="access-intro">Sử dụng email Google do VKU cấp.</p>

            <button className="primary-action" type="button" onClick={onSignIn} disabled={!ssoEnabled || busy}>
              <span className="google-mark"><GoogleMark /></span>
              <span>{busy ? 'Đang xử lý…' : 'Đăng nhập bằng Google'}</span>
            </button>
            {ready && !ssoEnabled && !error && <p className="auth-caption">Google SSO chưa được cấu hình.</p>}

            {error && <div className="auth-error" role="alert">
              {error}{offline && <button type="button" onClick={onRetry}>Thử lại</button>}
            </div>}

            {samples.length > 0 && <form className="sample-sign-in" onSubmit={submitSample}>
              <label htmlFor="fms-sample">Tài khoản mẫu</label>
              <div className="sample-controls">
                <select id="fms-sample" value={selectedSample} onChange={event => setSampleCode(event.target.value)} disabled={busy}>
                  {samples.map(sample => <option value={sample.code} key={sample.code}>{sample.name}</option>)}
                </select>
                <button className="secondary-action" type="submit" disabled={!selectedSample || busy}>Vào thử</button>
              </div>
            </form>}
          </div>
          <footer className="support">
            <Icon name="help" size={17} /><p>Cần hỗ trợ? Liên hệ bộ phận CNTT của Trường.</p>
          </footer>
        </div>
      </section>
    </main>
  );
}
