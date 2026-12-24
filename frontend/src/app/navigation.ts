import type { AdminTab } from '../features/auth/administration/AdministrationPage';
import type { IconName } from '../shared/Icons';
import type { Role } from '../shared/roles';

export type Screen = AdminTab | 'profile';
export type MenuItem = { screen: Screen; label: string; icon: IconName };
export type MenuGroup = { label: string; items: MenuItem[] };

const faculties: MenuItem = { screen: 'faculties', label: 'Khoa', icon: 'building' };
const departments: MenuItem = { screen: 'departments', label: 'Bộ môn', icon: 'branches' };
const peopleGroup: MenuGroup = { label: 'Người dùng', items: [{ screen: 'people', label: 'Người dùng và quyền', icon: 'shield' }] };
const accountGroup: MenuGroup = { label: 'Tài khoản', items: [{ screen: 'profile', label: 'Thông tin tài khoản', icon: 'person' }] };

export function menuFor(role: Role): MenuGroup[] {
  if (role === 'Admin') return [{ label: 'Danh mục', items: [faculties, departments] }, peopleGroup, accountGroup];
  if (role === 'Dean') return [{ label: 'Danh mục', items: [departments] }, peopleGroup, accountGroup];
  return [accountGroup];
}

export function adminTabsFor(role: Role): AdminTab[] {
  return menuFor(role).flatMap(group => group.items).flatMap(({ screen }) => screen === 'profile' ? [] : [screen]);
}

/** The requested tab when the role may open it, otherwise the first screen of that role. Null when the role has none. */
export function resolveAdminTab(role: Role, requested: unknown): AdminTab | null {
  const allowed = adminTabsFor(role);
  return allowed.find(tab => tab === requested) ?? (role === 'Dean' ? 'people' : allowed[0] ?? null);
}
