import type { AdminTab } from '../features/auth/administration/AdministrationPage';
import { canListLecturers, hasLecturerProfile } from '../features/lecturers/lecturer-access';
import { lecturerAddress, readLecturerAddress } from '../features/lecturers/lecturer-address';
import type { IconName } from '../shared/Icons';
import { roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';

export type Screen = AdminTab | 'lecturers' | 'my-profile' | 'account';
export type MenuItem = { screen: Screen; label: string; icon: IconName };
export type MenuGroup = { label: string; items: MenuItem[] };

type Person = { id: string; activeAssignment: { role: Role }; assignments: readonly { role: Role }[] };

/** What the address asks for. The person may not be allowed to see it. */
export type RequestedView =
  | { area: 'administration'; tab: unknown }
  | { area: 'lecturers'; lecturerId: string | null }
  | { area: 'account' };

/** What is shown. */
export type View = Exclude<RequestedView, { area: 'administration' }> | { area: 'administration'; tab: AdminTab };

export const landing: RequestedView = { area: 'administration', tab: null };

const faculties: MenuItem = { screen: 'faculties', label: 'Khoa', icon: 'building' };
const departments: MenuItem = { screen: 'departments', label: 'Bộ môn', icon: 'branches' };
const people: MenuItem = { screen: 'people', label: 'Người dùng và quyền', icon: 'shield' };
const lecturers: MenuItem = { screen: 'lecturers', label: roleLabels.Lecturer, icon: 'people' };
const myProfile: MenuItem = { screen: 'my-profile', label: 'Hồ sơ của tôi', icon: 'card' };
const account: MenuItem = { screen: 'account', label: 'Thông tin tài khoản', icon: 'person' };

const adminTabs: Partial<Record<Role, AdminTab[]>> = {
  Admin: ['faculties', 'departments', 'people'],
  Dean: ['departments', 'people'],
};

export function menuFor({ activeAssignment: { role }, assignments }: Person): MenuGroup[] {
  const isAllowed = ({ screen }: MenuItem) => adminTabs[role]?.some(tab => tab === screen) ?? false;
  const groups: MenuGroup[] = [
    { label: 'Danh mục', items: [faculties, departments].filter(isAllowed) },
    { label: 'Nhân sự', items: [...(canListLecturers(role) ? [lecturers] : []), ...(hasLecturerProfile(assignments) ? [myProfile] : [])] },
    { label: 'Người dùng', items: [people].filter(isAllowed) },
    { label: 'Tài khoản', items: [account] },
  ];
  return groups.filter(({ items }) => items.length > 0);
}

/** The requested tab when the role may open it, otherwise the first screen of that role. Null when the role has none. */
export function resolveAdminTab(role: Role, requested: unknown): AdminTab | null {
  const allowed = adminTabs[role] ?? [];
  return allowed.find(tab => tab === requested) ?? (role === 'Dean' ? 'people' : allowed[0] ?? null);
}

export function readView(pathname: string, historyState: unknown): RequestedView {
  if (pathname === '/profile') return { area: 'account' };
  const address = readLecturerAddress(pathname);
  if (address) return { area: 'lecturers', ...address };
  return { area: 'administration', tab: (historyState as { tab?: unknown } | null)?.tab };
}

/** The requested view when the role may open it, otherwise the landing screen of that role. */
export function resolveView(role: Role, requested: RequestedView): View {
  if (requested.area === 'account') return requested;
  if (requested.area === 'lecturers' && (requested.lecturerId !== null || canListLecturers(role))) return requested;
  const tab = resolveAdminTab(role, requested.area === 'administration' ? requested.tab : null);
  return tab ? { area: 'administration', tab } : { area: 'account' };
}

export function addressOf(view: RequestedView): string {
  if (view.area === 'account') return '/profile';
  return view.area === 'lecturers' ? lecturerAddress(view.lecturerId) : '/administration';
}

export function viewOf(screen: Screen, person: Pick<Person, 'id'>): View {
  if (screen === 'account') return { area: 'account' };
  if (screen === 'lecturers') return { area: 'lecturers', lecturerId: null };
  if (screen === 'my-profile') return { area: 'lecturers', lecturerId: person.id };
  return { area: 'administration', tab: screen };
}

/** The menu item that belongs to a view. The profile of another person belongs to the list. */
export function screenOf(view: View, person: Pick<Person, 'id'>): Screen {
  if (view.area === 'account') return 'account';
  if (view.area === 'administration') return view.tab;
  return view.lecturerId === person.id ? 'my-profile' : 'lecturers';
}
