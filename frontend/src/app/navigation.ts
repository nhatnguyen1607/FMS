import type { AdminTab } from '../features/auth/administration/AdministrationPage';
import { canSeePrograms, canSeeSyllabuses } from '../features/curriculum/curriculum-access';
import { curriculumAddress, readCurriculumAddress } from '../features/curriculum/curriculum-address';
import type { CurriculumView } from '../features/curriculum/curriculum-address';
import { canListLecturers, hasLecturerProfile } from '../features/lecturers/lecturer-access';
import { lecturerAddress, readLecturerAddress } from '../features/lecturers/lecturer-address';
import { canDeclare, canSeeOutputs } from '../features/research/research-access';
import { readResearchAddress, researchAddress } from '../features/research/research-address';
import type { ResearchView } from '../features/research/research-address';
import { canSeePlans, hasOwnTeaching } from '../features/teaching/teaching-access';
import { readTeachingAddress, teachingAddress } from '../features/teaching/teaching-address';
import type { TeachingView } from '../features/teaching/teaching-address';
import { canSeeTheses } from '../features/theses/thesis-access';
import { readThesisAddress, thesisAddress } from '../features/theses/thesis-address';
import type { ThesisView } from '../features/theses/thesis-address';
import { canSeeWorkloads, hasOwnWorkload } from '../features/workloads/workloads-access';
import { readWorkloadsAddress, workloadsAddress } from '../features/workloads/workloads-address';
import type { WorkloadsView } from '../features/workloads/workloads-address';
import type { IconName } from '../shared/Icons';
import { roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';
import type { ActiveRole } from '../shared/session';

export type Screen = AdminTab | TeachingView['area'] | ThesisView['area'] | ResearchView['area'] | WorkloadsView['area'] | CurriculumView['area'] | 'lecturers' | 'my-profile' | 'account';
export type MenuItem = { screen: Screen; label: string; icon: IconName };
export type MenuGroup = { label: string; items: MenuItem[] };

type Person = { id: string; activeAssignment: ActiveRole; assignments: readonly { role: Role }[] };

/** What the address asks for. The person may not be allowed to see it. */
export type RequestedView =
  | { area: 'administration'; tab: unknown }
  | { area: 'lecturers'; lecturerId: string | null }
  | TeachingView
  | ThesisView
  | ResearchView
  | WorkloadsView
  | CurriculumView
  | { area: 'account' };

/** What is shown. */
export type View = Exclude<RequestedView, { area: 'administration' }> | { area: 'administration'; tab: AdminTab };

export const landing: RequestedView = { area: 'administration', tab: null };

const faculties: MenuItem = { screen: 'faculties', label: 'Khoa', icon: 'building' };
const departments: MenuItem = { screen: 'departments', label: 'Bộ môn', icon: 'branches' };
const people: MenuItem = { screen: 'people', label: 'Người dùng và quyền', icon: 'shield' };
const lecturers: MenuItem = { screen: 'lecturers', label: roleLabels.Lecturer, icon: 'people' };
const myProfile: MenuItem = { screen: 'my-profile', label: 'Hồ sơ của tôi', icon: 'card' };
const plans: MenuItem = { screen: 'plans', label: 'Phân công giảng dạy', icon: 'education' };
const courses: MenuItem = { screen: 'courses', label: 'Học phần', icon: 'book' };
const programs: MenuItem = { screen: 'programs', label: 'Chương trình đào tạo', icon: 'layers' };
const syllabuses: MenuItem = { screen: 'syllabuses', label: 'Đề cương học phần', icon: 'checklist' };
const myTeaching: MenuItem = { screen: 'my-teaching', label: 'Lịch dạy của tôi', icon: 'calendar' };
const theses: MenuItem = { screen: 'theses', label: 'Khóa luận tốt nghiệp', icon: 'certificate' };
const councils: MenuItem = { screen: 'councils', label: 'Hội đồng bảo vệ', icon: 'council' };
const outputs: MenuItem = { screen: 'outputs', label: 'Kê khai nghiên cứu', icon: 'research' };
const myResearch: MenuItem = { screen: 'my-research', label: 'Nghiên cứu của tôi', icon: 'document' };
const workloads: MenuItem = { screen: 'workloads', label: 'Giờ cả năm', icon: 'clock' };
const facultyRules: MenuItem = { screen: 'faculty-rules', label: 'Hệ số và định mức', icon: 'sliders' };
const myWorkload: MenuItem = { screen: 'my-workload', label: 'Giờ của tôi', icon: 'timer' };
const account: MenuItem = { screen: 'account', label: 'Thông tin tài khoản', icon: 'person' };

const adminTabs: Partial<Record<Role, AdminTab[]>> = {
  Admin: ['faculties', 'departments', 'people'],
  Dean: ['departments', 'people'],
};

export function menuFor({ activeAssignment, assignments }: Person): MenuGroup[] {
  const { role } = activeAssignment;
  const isAllowed = ({ screen }: MenuItem) => adminTabs[role]?.some(tab => tab === screen) ?? false;
  const groups: MenuGroup[] = [
    { label: 'Danh mục', items: [faculties, departments].filter(isAllowed) },
    {
      label: 'Giảng dạy', items: [
        ...(canSeePlans(activeAssignment) ? [plans, courses] : []), ...(canSeePrograms(activeAssignment) ? [programs] : []),
        ...(canSeeSyllabuses(activeAssignment) ? [syllabuses] : []), ...(hasOwnTeaching(activeAssignment) ? [myTeaching] : []),
      ],
    },
    { label: 'Khóa luận', items: canSeeTheses(activeAssignment) ? [theses, councils] : [] },
    { label: 'Nghiên cứu', items: [...(canSeeOutputs(activeAssignment) ? [outputs] : []), ...(canDeclare(activeAssignment) ? [myResearch] : [])] },
    { label: 'Định mức giờ', items: [...(canSeeWorkloads(role) ? [workloads] : []), facultyRules, ...(hasOwnWorkload(role) ? [myWorkload] : [])] },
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
  const teaching = readTeachingAddress(pathname);
  if (teaching) return teaching;
  const thesis = readThesisAddress(pathname);
  if (thesis) return thesis;
  const research = readResearchAddress(pathname);
  if (research) return research;
  const yearlyHours = readWorkloadsAddress(pathname);
  if (yearlyHours) return yearlyHours;
  const curriculum = readCurriculumAddress(pathname);
  if (curriculum) return curriculum;
  return { area: 'administration', tab: (historyState as { tab?: unknown } | null)?.tab };
}

/** The requested view when the role may open it, otherwise the landing screen of that role. */
export function resolveView(active: ActiveRole, requested: RequestedView): View {
  const { role } = active;
  if (requested.area === 'account') return requested;
  if (requested.area === 'lecturers' && (requested.lecturerId !== null || canListLecturers(role))) return requested;
  if ((requested.area === 'plans' || requested.area === 'courses') && canSeePlans(active)) return requested;
  if (requested.area === 'my-teaching' && hasOwnTeaching(active)) return requested;
  if ((requested.area === 'theses' || requested.area === 'councils') && canSeeTheses(active)) return requested;
  if (requested.area === 'outputs' && (requested.id !== null || canSeeOutputs(active))) return requested;
  if (requested.area === 'my-research' && canDeclare(active)) return requested;
  if (requested.area === 'faculty-rules') return requested;
  if (requested.area === 'programs' && canSeePrograms(active)) return requested;
  if (requested.area === 'syllabuses' && canSeeSyllabuses(active)) return requested;
  if (requested.area === 'workloads' && canSeeWorkloads(role)) return requested;
  if (requested.area === 'my-workload' && hasOwnWorkload(role)) return requested;
  const tab = resolveAdminTab(role, requested.area === 'administration' ? requested.tab : null);
  return tab ? { area: 'administration', tab } : { area: 'account' };
}

export function addressOf(view: RequestedView): string {
  if (view.area === 'account') return '/profile';
  if (view.area === 'administration') return '/administration';
  if (view.area === 'lecturers') return lecturerAddress(view.lecturerId);
  if (view.area === 'outputs' || view.area === 'my-research') return researchAddress(view);
  if (view.area === 'faculty-rules' || view.area === 'workloads' || view.area === 'my-workload') return workloadsAddress(view);
  if (view.area === 'programs' || view.area === 'syllabuses') return curriculumAddress(view);
  return view.area === 'theses' || view.area === 'councils' ? thesisAddress(view) : teachingAddress(view);
}

export function viewOf(screen: Screen, person: Pick<Person, 'id'>): View {
  if (screen === 'account') return { area: 'account' };
  if (screen === 'lecturers') return { area: 'lecturers', lecturerId: null };
  if (screen === 'my-profile') return { area: 'lecturers', lecturerId: person.id };
  if (screen === 'plans') return { area: 'plans', planId: null };
  if (screen === 'theses' || screen === 'councils') return { area: screen, id: null };
  if (screen === 'outputs') return { area: 'outputs', id: null };
  if (screen === 'programs' || screen === 'syllabuses') return { area: screen, id: null };
  if (screen === 'faculty-rules' || screen === 'workloads' || screen === 'my-workload') return { area: screen };
  if (screen === 'courses' || screen === 'my-teaching' || screen === 'my-research') return { area: screen };
  return { area: 'administration', tab: screen };
}

/** The menu item that belongs to a view. The profile of another person belongs to the list, and an output belongs to the own outputs of a person without the list. */
export function screenOf(view: View, person: Omit<Person, 'assignments'>): Screen {
  if (view.area === 'account') return 'account';
  if (view.area === 'administration') return view.tab;
  if (view.area === 'outputs' && !canSeeOutputs(person.activeAssignment)) return 'my-research';
  if (view.area !== 'lecturers') return view.area;
  return view.lecturerId === person.id ? 'my-profile' : 'lecturers';
}
