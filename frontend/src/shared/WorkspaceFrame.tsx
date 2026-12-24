import type { ReactNode } from 'react';
import { Icon } from './Icons';
import './workspace.css';

export function WorkspaceUser({ name, role }: { name: string; role?: string }) {
  const words = name.trim().split(/\s+/);
  const initials = words.slice(-2).map(word => Array.from(word)[0]).join('').toLocaleUpperCase('vi-VN');
  return <div className="dash-user">
    <span className="dash-avatar" aria-hidden="true">{initials}</span>
    <div><strong>{name}</strong>{role && <span className="dash-user-role">{role}</span>}</div>
  </div>;
}

export function WorkspaceBreadcrumb({ area, current }: { area: string; current: string }) {
  return <span className="dash-breadcrumb">
    <span className="dash-breadcrumb-area">{area}</span>
    <span className="dash-breadcrumb-sep" aria-hidden="true">/</span>
    <strong className="dash-breadcrumb-current">{current}</strong>
  </span>;
}

export function WorkspaceFrame({ children, navigation, navigationLabel, context, account, onExit, exitDisabled, exitLabel = 'Đăng xuất', className = '' }: {
  children: ReactNode; navigation: ReactNode; navigationLabel: string; context: ReactNode; account: ReactNode;
  onExit: () => void; exitDisabled?: boolean; exitLabel?: string; className?: string;
}) {
  return <div className={`dash-shell ${className}`}>
    <a className="dash-skip" href="#main-content">Đến nội dung chính</a>
    <aside className="dash-rail">
      <div className="dash-rail-inner">
        <div className="dash-brand">
          <span className="dash-logo"><img src="/vku-logo.png" alt="VKU" width="52" height="52" /></span>
          <div><strong>FMS VKU</strong><span>Hệ thống quản lý Khoa</span></div>
        </div>
        <nav className="dash-nav" aria-label={navigationLabel}>{navigation}</nav>
      </div>
    </aside>
    <div className="dash-workspace">
      <header className="dash-topbar">
        <div className="dash-context">{context}</div>
        <div className="dash-account">{account}
          <button className="dash-button dash-exit" type="button" onClick={onExit} disabled={exitDisabled}>
            <Icon name="exit" size={17} />{exitDisabled ? 'Đang đăng xuất…' : exitLabel}
          </button>
        </div>
      </header>
      {children}
    </div>
  </div>;
}
