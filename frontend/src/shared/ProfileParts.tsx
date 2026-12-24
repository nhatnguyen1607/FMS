import type { ReactNode } from 'react';
import { userInitials } from './user-initials';
import './profile-layout.css';

export const missingValue = 'Chưa cập nhật';

export function Fact({ label, value }: { label: string; value: string | null }) {
  return <div>
    <dt>{label}</dt>
    {value ? <dd>{value}</dd> : <dd className="is-empty">{missingValue}</dd>}
  </div>;
}

export function ProfileHead({ label, name, children }: { label: string; name: string; children: ReactNode }) {
  return <section className="workspace-panel profile-head" aria-label={label}>
    <span className="profile-avatar" aria-hidden="true">{userInitials(name)}</span>
    <div className="profile-head-body">
      <h2 className="profile-name">{name}</h2>
      {children}
    </div>
  </section>;
}
