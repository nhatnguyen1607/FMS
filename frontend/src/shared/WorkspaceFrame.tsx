import { useId, useState } from 'react';
import type { ReactNode } from 'react';
import { Icon } from './Icons';
import { userInitials } from './user-initials';
import './workspace.css';
import './workspace-controls.css';

/** The name is plain text unless `nameLink` gives a link that shows it. */
export function WorkspaceUser({ name, role, nameLink }: { name: string; role?: string; nameLink?: ReactNode }) {
  const initials = userInitials(name);
  return <div className="workspace-user">
    <span className="workspace-avatar" aria-hidden="true">{initials}</span>
    <div><strong>{nameLink ?? name}</strong>{role && <span className="workspace-user-role"><BreakableEmail text={role} /></span>}</div>
  </div>;
}

/** Lets a long email continue on the next line after the @ instead of inside a word. */
function BreakableEmail({ text }: { text: string }) {
  const domainStart = text.indexOf('@') + 1;
  return <>{text.slice(0, domainStart)}<wbr />{text.slice(domainStart)}</>;
}

export function WorkspaceBreadcrumb({ area, current }: { area: string; current: string }) {
  return <span className="workspace-breadcrumb">
    <span className="workspace-breadcrumb-area">{area}</span>
    <span className="workspace-breadcrumb-sep" aria-hidden="true">/</span>
    <strong className="workspace-breadcrumb-current">{current}</strong>
  </span>;
}

export function WorkspaceNavGroup({ label, children }: { label: string; children: ReactNode }) {
  const labelId = useId();
  return <div className="workspace-nav-group" role="group" aria-labelledby={labelId}>
    <span className="workspace-nav-label" id={labelId}>{label}</span>
    {children}
  </div>;
}

/** A phone hides the areas behind one button, so that the page starts on the first screen. Wider screens always show them. */
function WorkspaceNavigation({ label, children }: { label: string; children: ReactNode }) {
  const [open, setOpen] = useState(false);
  const areasId = useId();
  return <nav aria-label={label}>
    <button className="workspace-menu-button" type="button" aria-expanded={open} aria-controls={areasId} onClick={() => setOpen(!open)}>
      <Icon name={open ? 'cross' : 'menu'} size={18} />Menu
    </button>
    <div className={`workspace-nav ${open ? '' : 'is-closed'}`} id={areasId} onClick={() => setOpen(false)}>{children}</div>
  </nav>;
}

export function WorkspaceFrame({ children, navigation, navigationLabel, context, account, onExit, exitDisabled, exitLabel = 'Đăng xuất', className = '' }: {
  children: ReactNode; navigation: ReactNode; navigationLabel: string; context: ReactNode; account: ReactNode;
  onExit: () => void; exitDisabled?: boolean; exitLabel?: string; className?: string;
}) {
  return <div className={`workspace-shell ${className}`}>
    <a className="workspace-skip" href="#main-content">Đến nội dung chính</a>
    <aside className="workspace-rail">
      <div className="workspace-rail-inner">
        <div className="workspace-brand">
          <span className="workspace-logo"><img src="/vku-logo.png" alt="VKU" width="52" height="52" /></span>
          <strong>FMS VKU</strong>
          <span className="workspace-brand-sub">Hệ thống quản lý Khoa</span>
        </div>
        <WorkspaceNavigation label={navigationLabel}>{navigation}</WorkspaceNavigation>
      </div>
    </aside>
    <div className="workspace-content">
      <header className="workspace-topbar">
        <div className="workspace-context">{context}</div>
        <div className="workspace-account">{account}
          <button className="workspace-button workspace-exit" type="button" onClick={onExit} disabled={exitDisabled}>
            <Icon name="exit" size={17} />{exitDisabled ? 'Đang đăng xuất…' : exitLabel}
          </button>
        </div>
      </header>
      {children}
    </div>
  </div>;
}
