import { canSeeClasses, canSeeGrades, canSeeNotebook, canSeeResults, canSeeScholarships } from '../features/advising/advising-access';
import { advisingAddress, readAdvisingAddress } from '../features/advising/advising-address';
import type { AdvisingView } from '../features/advising/advising-address';
import type { AdminTab } from '../features/auth/administration/AdministrationPage';
import { canSeePrograms, canSeeSyllabuses } from '../features/curriculum/curriculum-access';
import { curriculumAddress, readCurriculumAddress } from '../features/curriculum/curriculum-address';
import type { CurriculumView } from '../features/curriculum/curriculum-address';
import { dashboardAddress, readDashboardAddress } from '../features/dashboard/dashboard-address';
import type { DashboardView } from '../features/dashboard/dashboard-address';
import { canManageDelegations, canSeeOwnRequests, canSeeRequests } from '../features/eoffice/eoffice-access';
import { eofficeAddress, readEOfficeAddress } from '../features/eoffice/eoffice-address';
import type { EOfficeView } from '../features/eoffice/eoffice-address';
import { canSeeHistory } from '../features/history/history-access';
import { historyAddress, readHistoryAddress } from '../features/history/history-address';
import type { HistoryView } from '../features/history/history-address';
import { canSeeLabs, canSeeRoomUse } from '../features/labs/labs-access';
import { labsAddress, readLabsAddress } from '../features/labs/labs-address';
import type { LabsView } from '../features/labs/labs-address';
import { canListLecturers, hasLecturerProfile } from '../features/lecturers/lecturer-access';
import { lecturerAddress, readLecturerAddress } from '../features/lecturers/lecturer-address';
import { notificationsAddress, readNotificationsAddress } from '../features/notifications/notifications-address';
import type { NotificationsView } from '../features/notifications/notifications-address';
import { canDeclare, canSeeOutputs } from '../features/research/research-access';
import { readResearchAddress, researchAddress } from '../features/research/research-address';
import type { ResearchView } from '../features/research/research-address';
import { canSeeStudentResearch } from '../features/student-research/student-research-access';
import { readStudentResearchAddress, studentResearchAddress } from '../features/student-research/student-research-address';
import type { StudentResearchView } from '../features/student-research/student-research-address';
import { canSeePlans, hasOwnTeaching } from '../features/teaching/teaching-access';
import { readTeachingAddress, teachingAddress } from '../features/teaching/teaching-address';
import type { TeachingView } from '../features/teaching/teaching-address';
import { canSeeTheses } from '../features/theses/thesis-access';
import { readThesisAddress, thesisAddress } from '../features/theses/thesis-address';
import type { ThesisView } from '../features/theses/thesis-address';
import { canSeeRules, canSeeWorkloads, hasOwnWorkload } from '../features/workloads/workloads-access';
import { readWorkloadsAddress, workloadsAddress } from '../features/workloads/workloads-address';
import type { WorkloadsView } from '../features/workloads/workloads-address';
import type { IconName } from '../shared/Icons';
import { roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';
import type { ActiveRole } from '../shared/session';

export type Screen = 'dashboard' | AdminTab | TeachingView['area'] | ThesisView['area'] | ResearchView['area'] | StudentResearchView['area'] | WorkloadsView['area'] | CurriculumView['area'] | EOfficeView['area'] | LabsView['area'] | AdvisingView['area'] | 'lecturers' | 'my-profile' | 'notifications' | 'history' | 'account';
/** `own` is the screen of the person's own records, when the page of the unit leads to it. */
export type MenuItem = { screen: Screen; label: string; icon: IconName; own?: Screen };
export type MenuGroup = { label: string; items: MenuItem[] };

type Person = { id: string; activeAssignment: ActiveRole; assignments: readonly { role: Role }[] };

/** What the address asks for. The person may not be allowed to see it. */
export type RequestedView =
  | DashboardView
  | { area: 'administration'; tab: unknown }
  | { area: 'lecturers'; lecturerId: string | null }
  | TeachingView
  | ThesisView
  | ResearchView
  | StudentResearchView
  | WorkloadsView
  | CurriculumView
  | EOfficeView
  | LabsView
  | AdvisingView
  | NotificationsView
  | HistoryView
  | { area: 'account' };

/** What is shown. */
export type View = Exclude<RequestedView, { area: 'administration' }> | { area: 'administration'; tab: AdminTab };

export type NotificationLink =
  | { kind: 'open'; view: View; href: string }
  | { kind: 'switch-scope' }
  | { kind: 'none' };

export const landing: RequestedView = { area: 'dashboard' };

const dashboard: MenuItem = { screen: 'dashboard', label: 'Tổng quan', icon: 'dashboard' };
const faculties: MenuItem = { screen: 'faculties', label: 'Khoa', icon: 'building' };
const departments: MenuItem = { screen: 'departments', label: 'Bộ môn', icon: 'branches' };
const schoolData: MenuItem = { screen: 'school-data', label: 'Dữ liệu các phòng', icon: 'layers' };
const people: MenuItem = { screen: 'people', label: 'Người dùng và quyền', icon: 'shield' };
const history: MenuItem = { screen: 'history', label: 'Lịch sử thao tác', icon: 'history' };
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
const studentProjects: MenuItem = { screen: 'student-projects', label: 'Sinh viên nghiên cứu', icon: 'people' };
const conferences: MenuItem = { screen: 'conferences', label: 'Hội thảo khoa học', icon: 'calendar' };
const workloads: MenuItem = { screen: 'workloads', label: 'Giờ cả năm', icon: 'clock' };
const facultyRules: MenuItem = { screen: 'faculty-rules', label: 'Hệ số và định mức', icon: 'sliders' };
const myWorkload: MenuItem = { screen: 'my-workload', label: 'Giờ của tôi', icon: 'timer' };
const requests: MenuItem = { screen: 'requests', label: 'Đơn từ', icon: 'document' };
const myRequests: MenuItem = { screen: 'my-requests', label: 'Đơn của tôi', icon: 'card' };
const delegations: MenuItem = { screen: 'delegations', label: 'Ủy quyền', icon: 'shield' };
const labs: MenuItem = { screen: 'labs', label: 'Phòng và thiết bị', icon: 'research' };
const labBookings: MenuItem = { screen: 'lab-bookings', label: 'Lịch đặt phòng', icon: 'calendar' };
const equipmentReports: MenuItem = { screen: 'equipment-reports', label: 'Phiếu báo hỏng', icon: 'alert' };
const studentClasses: MenuItem = { screen: 'student-classes', label: 'Lớp sinh viên', icon: 'people' };
const studentResults: MenuItem = { screen: 'student-results', label: 'Kết quả học tập', icon: 'checklist' };
const scholarships: MenuItem = { screen: 'scholarships', label: 'Học bổng', icon: 'certificate' };
const grades: MenuItem = { screen: 'grades', label: 'Phổ điểm', icon: 'layers' };
const advisingNotes: MenuItem = { screen: 'advising-notes', label: 'Sổ tay cố vấn', icon: 'book' };
const account: MenuItem = { screen: 'account', label: 'Thông tin tài khoản', icon: 'person' };

const adminTabs: Partial<Record<Role, AdminTab[]>> = {
  Admin: ['faculties', 'departments', 'school-data', 'people'],
  Dean: ['departments', 'people'],
};

/** The same records seen for the unit and for oneself share one place in the menu. The page switches between the two. */
function mergeOwn(unit: MenuItem | false, own: MenuItem | false): MenuItem[] {
  if (unit && own) return [{ ...unit, own: own.screen }];
  return [unit, own].filter(item => item !== false);
}

/** Whether the page of this screen offers both the records of the unit and those of the person. */
export function hasScopeTabs(screen: Screen, menu: readonly MenuGroup[]): boolean {
  return menu.some(({ items }) => items.some(item => item.own !== undefined && isShownBy(item, screen)));
}

export function isShownBy(item: MenuItem, screen: Screen | null): boolean {
  return screen !== null && (item.screen === screen || item.own === screen);
}

export function menuFor({ activeAssignment, assignments }: Person): MenuGroup[] {
  const { role } = activeAssignment;
  const isAllowed = ({ screen }: MenuItem) => adminTabs[role]?.some(tab => tab === screen) ?? false;
  const groups: MenuGroup[] = [
    { label: 'Tổng quan', items: [dashboard] },
    { label: 'Danh mục', items: [faculties, departments, schoolData].filter(isAllowed) },
    {
      label: 'Giảng dạy', items: [
        ...(canSeePlans(activeAssignment) ? [plans, courses] : []), ...(canSeePrograms(activeAssignment) ? [programs] : []),
        ...(canSeeSyllabuses(activeAssignment) ? [syllabuses] : []), ...(hasOwnTeaching(role) ? [myTeaching] : []),
      ],
    },
    { label: 'Khóa luận', items: canSeeTheses(activeAssignment) ? [theses, councils] : [] },
    { label: 'Nghiên cứu', items: [...mergeOwn(canSeeOutputs(activeAssignment) && outputs, canDeclare(activeAssignment) && myResearch), ...(canSeeStudentResearch(activeAssignment) ? [studentProjects, conferences] : [])] },
    { label: 'Định mức giờ', items: [...mergeOwn(canSeeWorkloads(role) && workloads, hasOwnWorkload(role) && myWorkload), ...(canSeeRules(role) ? [facultyRules] : [])] },
    {
      label: 'E-Office', items: [
        ...mergeOwn(canSeeRequests(activeAssignment) && requests, canSeeOwnRequests(activeAssignment) && myRequests),
        ...(canManageDelegations(activeAssignment) ? [delegations] : []),
      ],
    },
    { label: 'Phòng Lab', items: [...(canSeeLabs(activeAssignment) ? [labs] : []), ...(canSeeRoomUse(activeAssignment) ? [labBookings, equipmentReports] : [])] },
    {
      label: 'Cố vấn học tập', items: [
        ...(canSeeClasses(activeAssignment) ? [studentClasses] : []),
        ...(canSeeResults(activeAssignment) ? [studentResults] : []),
        ...(canSeeScholarships(activeAssignment) ? [scholarships] : []),
        ...(canSeeGrades(activeAssignment) ? [grades] : []),
        ...(canSeeNotebook(activeAssignment) ? [advisingNotes] : []),
      ],
    },
    { label: 'Nhân sự', items: [...(canListLecturers(role) ? [lecturers] : []), ...(hasLecturerProfile(assignments) ? [myProfile] : [])] },
    { label: 'Người dùng', items: [...[people].filter(isAllowed), ...(canSeeHistory(role) ? [history] : [])] },
    { label: 'Tài khoản', items: [account] },
  ];
  return groups.filter(({ items }) => items.length > 0);
}

/** The requested tab when the role may open it, otherwise the first screen of that role. Null when the role has none. */
export function resolveAdminTab(role: Role, requested: unknown): AdminTab | null {
  const allowed = adminTabs[role] ?? [];
  return allowed.find(tab => tab === requested) ?? (role === 'Dean' ? 'people' : allowed[0] ?? null);
}

export function readView(pathname: string, historyState: unknown, search = ''): RequestedView {
  const splitIndex = search === '' ? pathname.indexOf('?') : -1;
  const path = splitIndex >= 0 ? pathname.slice(0, splitIndex) : pathname;
  const query = splitIndex >= 0 ? pathname.slice(splitIndex + 1) : search;
  if (path === '/profile') return { area: 'account' };
  const notification = readNotificationsAddress(path);
  if (notification) return notification;
  const auditHistory = readHistoryAddress(path);
  if (auditHistory) return auditHistory;
  const address = readLecturerAddress(path);
  if (address) return { area: 'lecturers', ...address };
  const teaching = readTeachingAddress(path);
  if (teaching) return teaching;
  const thesis = readThesisAddress(path);
  if (thesis) return thesis;
  const research = readResearchAddress(path);
  if (research) return research;
  const studentResearch = readStudentResearchAddress(path);
  if (studentResearch) return studentResearch;
  const yearlyHours = readWorkloadsAddress(path);
  if (yearlyHours) return yearlyHours;
  const curriculum = readCurriculumAddress(path);
  if (curriculum) return curriculum;
  const eoffice = readEOfficeAddress(path);
  if (eoffice) return eoffice;
  const lab = readLabsAddress(path);
  if (lab) return lab;
  const advising = readAdvisingAddress(path, query);
  if (advising) return advising;
  if (path === '/administration' || path === '/administration/') {
    // A link names the tab in the address. After that the history keeps it.
    return { area: 'administration', tab: (historyState as { tab?: unknown } | null)?.tab ?? new URLSearchParams(query).get('tab') };
  }
  const dashboardView = readDashboardAddress(path);
  if (dashboardView) return dashboardView;
  return landing;
}

/** The requested view when the role may open it, otherwise the landing screen of that role. */
export function resolveView(active: ActiveRole, requested: RequestedView): View {
  const { role } = active;
  if (requested.area === 'dashboard') return requested;
  if (requested.area === 'account' || requested.area === 'notifications') return requested;
  if (requested.area === 'history' && canSeeHistory(role)) return requested;
  if (requested.area === 'lecturers' && (requested.lecturerId !== null || canListLecturers(role))) return requested;
  if ((requested.area === 'plans' || requested.area === 'courses') && canSeePlans(active)) return requested;
  if (requested.area === 'my-teaching' && hasOwnTeaching(role)) return requested;
  if ((requested.area === 'theses' || requested.area === 'councils') && canSeeTheses(active)) return requested;
  if (requested.area === 'outputs' && (canSeeOutputs(active) || (requested.id !== null && canDeclare(active)))) return requested;
  if (requested.area === 'my-research' && canDeclare(active)) return requested;
  if ((requested.area === 'student-projects' || requested.area === 'conferences') && canSeeStudentResearch(active)) return requested;
  if (requested.area === 'faculty-rules' && canSeeRules(role)) return requested;
  if (requested.area === 'programs' && canSeePrograms(active)) return requested;
  if (requested.area === 'syllabuses' && canSeeSyllabuses(active)) return requested;
  if (requested.area === 'workloads' && canSeeWorkloads(role)) return requested;
  if (requested.area === 'my-workload' && hasOwnWorkload(role)) return requested;
  if (requested.area === 'requests' && (canSeeRequests(active) || (requested.id !== null && canSeeOwnRequests(active)))) return requested;
  if (requested.area === 'my-requests' && canSeeOwnRequests(active)) return requested;
  if (requested.area === 'delegations' && canManageDelegations(active)) return requested;
  if (requested.area === 'labs' && canSeeLabs(active)) return requested;
  if ((requested.area === 'lab-bookings' || requested.area === 'equipment-reports') && canSeeRoomUse(active)) return requested;
  if (requested.area === 'student-classes' && canSeeClasses(active)) return requested;
  if (requested.area === 'student-results' && canSeeResults(active)) return requested;
  if (requested.area === 'scholarships' && canSeeScholarships(active)) return requested;
  if (requested.area === 'grades' && canSeeGrades(active)) return requested;
  if (requested.area === 'advising-notes' && canSeeNotebook(active)) return requested;
  if (requested.area === 'administration') {
    const tab = resolveAdminTab(role, requested.tab);
    if (tab) return { area: 'administration', tab };
  }
  return { area: 'dashboard' };
}

/** Returns true for list screens that keep their own filter state in the URL query string. */
export function keepsAddressFilters(view: View): boolean {
  switch (view.area) {
    case 'notifications':
    case 'history':
    case 'courses':
    case 'my-research':
    case 'workloads':
    case 'my-requests':
    case 'scholarships':
      return true;
    case 'lecturers':
      return view.lecturerId === null;
    case 'plans':
      return view.planId === null;
    case 'grades':
      return view.courseId === null;
    case 'theses':
    case 'councils':
    case 'outputs':
    case 'student-projects':
    case 'conferences':
    case 'syllabuses':
    case 'requests':
    case 'labs':
    case 'lab-bookings':
    case 'equipment-reports':
    case 'student-classes':
    case 'student-results':
    case 'advising-notes':
      return view.id === null;
    case 'administration':
      return view.tab === 'people';
    case 'dashboard':
    case 'account':
    case 'my-teaching':
    case 'programs':
    case 'faculty-rules':
    case 'my-workload':
    case 'delegations':
      return false;
  }
}

export function addressOf(view: RequestedView): string {
  if (view.area === 'dashboard') return dashboardAddress;
  if (view.area === 'account') return '/profile';
  if (view.area === 'notifications') return notificationsAddress;
  if (view.area === 'history') return historyAddress;
  if (view.area === 'administration') return '/administration';
  if (view.area === 'lecturers') return lecturerAddress(view.lecturerId);
  if (view.area === 'outputs' || view.area === 'my-research') return researchAddress(view);
  if (view.area === 'student-projects' || view.area === 'conferences') return studentResearchAddress(view);
  if (view.area === 'faculty-rules' || view.area === 'workloads' || view.area === 'my-workload') return workloadsAddress(view);
  if (view.area === 'programs' || view.area === 'syllabuses') return curriculumAddress(view);
  if (view.area === 'requests' || view.area === 'my-requests' || view.area === 'delegations') return eofficeAddress(view);
  if (view.area === 'labs' || view.area === 'lab-bookings' || view.area === 'equipment-reports') return labsAddress(view);
  if (view.area === 'student-classes' || view.area === 'student-results' || view.area === 'scholarships' || view.area === 'grades' || view.area === 'advising-notes') return advisingAddress(view);
  return view.area === 'theses' || view.area === 'councils' ? thesisAddress(view) : teachingAddress(view);
}

export function viewOf(screen: Screen, person: Pick<Person, 'id'>): View {
  if (screen === 'dashboard') return { area: 'dashboard' };
  if (screen === 'account' || screen === 'notifications' || screen === 'history') return { area: screen };
  if (screen === 'lecturers') return { area: 'lecturers', lecturerId: null };
  if (screen === 'my-profile') return { area: 'lecturers', lecturerId: person.id };
  if (screen === 'plans') return { area: 'plans', planId: null };
  if (screen === 'theses' || screen === 'councils') return { area: screen, id: null };
  if (screen === 'outputs') return { area: 'outputs', id: null };
  if (screen === 'student-projects' || screen === 'conferences') return { area: screen, id: null };
  if (screen === 'programs' || screen === 'syllabuses') return { area: screen, id: null };
  if (screen === 'requests') return { area: 'requests', id: null };
  if (screen === 'labs' || screen === 'lab-bookings' || screen === 'equipment-reports') return { area: screen, id: null };
  if (screen === 'student-classes' || screen === 'student-results' || screen === 'advising-notes') return { area: screen, id: null };
  if (screen === 'scholarships') return { area: screen };
  if (screen === 'grades') return { area: 'grades', courseId: null, semesterId: null };
  if (screen === 'my-requests' || screen === 'delegations') return { area: screen };
  if (screen === 'faculty-rules' || screen === 'workloads' || screen === 'my-workload') return { area: screen };
  if (screen === 'courses' || screen === 'my-teaching' || screen === 'my-research') return { area: screen };
  return { area: 'administration', tab: screen };
}

/** The menu item that belongs to a view. The profile of another person belongs to the list, and an output belongs to the own outputs of a person without the list. */
export function screenOf(view: View, person: Omit<Person, 'assignments'>): Screen {
  if (view.area === 'dashboard') return 'dashboard';
  if (view.area === 'account' || view.area === 'notifications' || view.area === 'history') return view.area;
  if (view.area === 'administration') return view.tab;
  if (view.area === 'outputs' && !canSeeOutputs(person.activeAssignment)) return 'my-research';
  if (view.area === 'requests' && !canSeeRequests(person.activeAssignment)) return 'my-requests';
  if (view.area !== 'lecturers') return view.area;
  return view.lecturerId === person.id ? 'my-profile' : 'lecturers';
}

export function notificationTarget(recordType: string, openId: string): RequestedView | null {
  if (recordType === 'teaching_plans') return { area: 'plans', planId: openId };
  if (recordType === 'own_teaching' || recordType === 'course_sections') return { area: 'my-teaching' };
  if (recordType === 'theses') return { area: 'theses', id: openId };
  if (recordType === 'thesis_councils') return { area: 'councils', id: openId };
  if (recordType === 'research_outputs') return { area: 'outputs', id: openId };
  if (recordType === 'student_projects') return { area: 'student-projects', id: openId };
  if (recordType === 'conferences') return { area: 'conferences', id: openId };
  if (recordType === 'syllabuses') return { area: 'syllabuses', id: openId };
  if (recordType === 'faculty_rules') return { area: 'faculty-rules' };
  if (recordType === 'lecturer_workloads') return { area: 'my-workload' };
  if (recordType === 'requests') return { area: 'requests', id: openId };
  if (recordType === 'delegations') return { area: 'requests', id: null };
  if (recordType === 'lab_rooms' || recordType === 'lab_equipment') return { area: 'labs', id: openId };
  if (recordType === 'lab_bookings') return { area: 'lab-bookings', id: openId };
  if (recordType === 'equipment_reports') return { area: 'equipment-reports', id: openId };
  if (recordType === 'student_classes') return { area: 'student-classes', id: openId };
  if (recordType === 'advising_entries') return { area: 'advising-notes', id: openId };
  return null;
}

function resolveTarget(active: ActiveRole, target: RequestedView): { view: View; href: string } | null {
  const view = resolveView(active, target);
  return view.area === target.area ? { view, href: addressOf(view) } : null;
}

export function resolveNotificationLink(
  session: Pick<Person, 'activeAssignment' | 'assignments'>,
  recordType: string,
  openId: string,
  recordName: string | null,
): NotificationLink {
  if (recordName === null) return { kind: 'none' };
  const requested = notificationTarget(recordType, openId);
  if (!requested) return { kind: 'none' };
  const link = resolveTarget(session.activeAssignment, requested);
  if (link) return { kind: 'open', ...link };
  return session.assignments.length > 1 ? { kind: 'switch-scope' } : { kind: 'none' };
}
