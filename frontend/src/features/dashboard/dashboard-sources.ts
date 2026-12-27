import type { IconName } from '../../shared/Icons';
import type { Page } from '../../shared/list-query';
import type { ActiveRole } from '../../shared/session';
import type { StatTone } from '../../shared/StatCards';
import type { WeekScheduleSection } from '../../shared/WeekSchedule';
import { dashboardBlocksFor } from './dashboard-access';
import type { AlertKey, CardKey, PendingKey } from './dashboard-access';
import { buildDashboardLink, pendingSectionId } from './dashboard-address';

export type DashboardWorkloadPart = { hours: number | null; quota: number | null; percent: number | null; incomplete: number };
export type DashboardWorkloadDepartment = {
  id: string | null;
  name: string | null;
  lecturers: number;
  short: number;
  teaching: DashboardWorkloadPart;
  research: DashboardWorkloadPart;
};
export type DashboardWorkloadRow = { person: { id: string; name: string }; missing: string[] };
export type DashboardWorkloadPage = Page<DashboardWorkloadRow> & {
  counts: { incomplete: number; below: number; met: number; overloaded: number | null; missingHours: number };
  departments: DashboardWorkloadDepartment[] | null;
  faculty: DashboardWorkloadDepartment | null;
};

export type DashboardRuleSheet = {
  academicYear: number;
  version: string | null;
  rules: { rule: { code: string; value: number }; approvedAt: string | null }[];
  canApprove: boolean;
};

export type DashboardOwnWorkload = {
  academicYear: number;
  missingHours: number | null;
  missing: string[];
  numbers: {
    teachingQuota: number | null;
    reductionHours: number | null;
    teachingHours: number | null;
    thesisHours: number | null;
    researchHours: number | null;
    researchQuota: number | null;
  };
};

export type DashboardOutputItem = {
  id: string;
  content: { title: string };
  declaredBy: { name: string };
  declaredAt: string;
  waitingSince: string | null;
};

export type DashboardStudentsPage = Page<{ id: string; name: string; code: string; class: { code: string } | null }> & {
  semester: { id: string; code: string } | null;
  counts: { students: number; warned: number };
};

export type DashboardClassesPage = Page<{ id: string; code: string }> & {
  semester: { id: string; code: string } | null;
  counts: { warned: number | null; warnedClasses: number | null };
};

export type DashboardHighFailureAlertItem = {
  id: string;
  code: string;
  name: string;
  departmentName: string;
  semester: { id: string; code: string };
  failureRate: number;
};

export type DashboardHighFailureAlerts = {
  total: number;
  /** How many semesters the courses come from, because departments can receive their results at different times. */
  semesters: number;
  items: DashboardHighFailureAlertItem[];
};

export type DashboardRequestItem = {
  id: string;
  code: string;
  title: string;
  author: { name: string };
  createdAt: string;
  current: { receivedAt: string; overdue: boolean } | null;
  cancelRequestedAt: string | null;
};

export type DashboardPlanItem = {
  plan: { id: string; departmentName: string; semesterCode: string; submitterName: string | null; submittedAt: string | null; overdue: boolean };
};

export type DashboardCouncilItem = {
  id: string;
  name: string;
  departmentName: string;
  semesterCode: string;
  submittedAt: string | null;
  overdue: boolean;
};

export type DashboardThesisItem = { id: string; studentCode: string; studentName: string };
export type DashboardSyllabusItem = { id: string; code: string; name: string; departmentName: string; waitingSince: string | null };
export type DashboardProjectItem = { id: string; title: string; supervisor: { name: string }; waitingSince: string | null };
export type DashboardConferenceItem = { id: string; name: string; faculty: { name: string }; waitingSince: string | null };
export type DashboardBookingItem = { id: string; room: { code: string; name: string }; usedOn: string; bookedBy: { name: string }; createdAt: string };
export type DashboardReportItem = { id: string; equipment: { code: string; name: string }; room: { code: string; name: string } };
export type DashboardRoomItem = { id: string; code: string; name: string };
export type DashboardOwnTeaching = { sections: WeekScheduleSection[] };

export type DashboardDelivery = {
  at: string;
  person: string | null;
  /** Null when the load was refused. */
  received: Record<string, number> | null;
  problemCount: number;
};

export type DashboardSchoolDataPage = {
  items: DashboardDelivery[];
  missingPeople: number;
};

export type SourceContext = {
  active: ActiveRole;
  /** Empty until the semesters are known. */
  year: string;
};

export const cardMeta: Record<CardKey, { label: string; tone: StatTone; icon: IconName; openHref: (year: string) => string }> = {
  'teaching-hours': {
    label: 'Giờ giảng dạy',
    tone: 'info',
    icon: 'clock',
    openHref: year => buildDashboardLink('/workloads', { year: year || undefined }),
  },
  'missing-hours': {
    label: 'Giờ giảng còn thiếu',
    tone: 'info',
    icon: 'clock',
    openHref: year => buildDashboardLink('/workloads', { year: year || undefined, state: 'BELOW' }),
  },
  'indexed-papers': {
    label: 'Bài ISI và Scopus',
    tone: 'research',
    icon: 'research',
    openHref: year => buildDashboardLink('/research-outputs', { category: 'INDEXED', status: 'APPROVED', academicYear: year || undefined }),
  },
  'warned-students': {
    label: 'Sinh viên bị cảnh báo',
    tone: 'danger',
    icon: 'alert',
    openHref: () => buildDashboardLink('/student-results', { warned: 'true' }),
  },
  'warned-classes': {
    label: 'Sinh viên bị cảnh báo',
    tone: 'danger',
    icon: 'alert',
    openHref: () => buildDashboardLink('/student-classes', { warned: 'true' }),
  },
  'pending-approvals': {
    label: 'Chờ bạn duyệt',
    tone: 'warning',
    icon: 'checklist',
    openHref: () => `#${pendingSectionId}`,
  },
  'my-workload': {
    label: 'Giờ của tôi',
    tone: 'info',
    icon: 'timer',
    openHref: () => buildDashboardLink('/my-workload'),
  },
  'my-requests': {
    label: 'Đơn của tôi đang chờ duyệt',
    tone: 'warning',
    icon: 'document',
    openHref: () => buildDashboardLink('/my-requests', { status: 'PENDING' }),
  },
  'unassigned-users': {
    label: 'Chờ cấp quyền',
    tone: 'warning',
    icon: 'shield',
    openHref: () => buildDashboardLink('/administration', { tab: 'people', role: 'unassigned' }),
  },
  'missing-people': {
    label: 'Không còn trong nhân sự',
    tone: 'danger',
    icon: 'people',
    openHref: () => buildDashboardLink('/administration', { tab: 'people', status: 'MISSING' }),
  },
  'broken-rooms': {
    label: 'Phòng có thiết bị hỏng',
    tone: 'warning',
    icon: 'alert',
    openHref: () => buildDashboardLink('/labs', { broken: 'true' }),
  },
  'school-data-load': {
    label: 'Nạp dữ liệu các phòng',
    tone: 'info',
    icon: 'layers',
    openHref: () => buildDashboardLink('/administration', { tab: 'school-data' }),
  },
};

export const alertSpecs: Record<AlertKey, {
  label: string;
  tone: 'danger' | 'warning';
  requestPath: (ctx: SourceContext) => string | null;
  openHref: (ctx: SourceContext) => string;
}> = {
  overloaded: {
    label: 'Giảng viên vượt 150%',
    tone: 'danger',
    requestPath: ({ year }) => (year ? buildDashboardLink('/workloads', { academicYear: year, overloaded: 'true', pageSize: '2' }) : null),
    openHref: ({ year }) => buildDashboardLink('/workloads', { year: year || undefined, overloaded: 'true' }),
  },
  'high-failure': {
    label: 'Học phần trượt trên 30%',
    tone: 'danger',
    requestPath: () => buildDashboardLink('/advising/grades/alerts', { pageSize: '2' }),
    openHref: () => highFailureListHref(),
  },
  'overdue-requests': {
    label: 'Đơn từ chờ quá 48 giờ',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/requests', { overdue: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/requests', { overdue: 'true' }),
  },
  'overdue-plans': {
    label: 'Phân công chờ quá 48 giờ',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/teaching-plans', { overdue: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/teaching-plans', { overdue: 'true', semesterId: '' }),
  },
  'overdue-councils': {
    label: 'Hội đồng chờ quá 48 giờ',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/thesis-councils', { overdue: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/thesis-councils', { overdue: 'true', semesterId: '' }),
  },
  'late-theses': {
    label: 'Khóa luận trễ mốc',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/theses', { late: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/theses', { late: 'true', semesterId: '' }),
  },
  'broken-equipment': {
    label: 'Phiếu báo hỏng chưa xong',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/labs/reports', { status: 'OPEN', pageSize: '2' }),
    openHref: () => buildDashboardLink('/equipment-reports', { status: 'OPEN' }),
  },
  'rooms-with-broken-equipment': {
    label: 'Phòng có thiết bị hỏng',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/labs/rooms', { broken: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/labs', { broken: 'true' }),
  },
  'advised-warned': {
    label: 'Sinh viên lớp cố vấn bị cảnh báo',
    tone: 'warning',
    requestPath: () => buildDashboardLink('/advising/students', { warned: 'true', pageSize: '2' }),
    openHref: () => buildDashboardLink('/student-results', { warned: 'true' }),
  },
};

export const pendingSpecs: Record<PendingKey, {
  label: string;
  requestPath: (ctx: SourceContext) => string | null;
  openListHref: (ctx: SourceContext) => string;
  openRecordHref: (id: string) => string;
}> = {
  requests: {
    label: 'Đơn từ',
    requestPath: () => buildDashboardLink('/requests', { waiting: 'true', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/requests', { waiting: 'true' }),
    openRecordHref: id => buildDashboardLink(`/requests/${id}`),
  },
  plans: {
    label: 'Phân công giảng dạy',
    requestPath: () => buildDashboardLink('/teaching-plans', { status: 'DEPT_PROPOSED', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/teaching-plans', { status: 'DEPT_PROPOSED', semesterId: '' }),
    openRecordHref: id => buildDashboardLink(`/teaching-plans/${id}`),
  },
  councils: {
    label: 'Hội đồng bảo vệ',
    requestPath: () => buildDashboardLink('/thesis-councils', { status: 'DEPT_PROPOSED', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/thesis-councils', { status: 'DEPT_PROPOSED', semesterId: '' }),
    openRecordHref: id => buildDashboardLink(`/thesis-councils/${id}`),
  },
  syllabuses: {
    label: 'Đề cương học phần',
    requestPath: ({ active }) => {
      const status = dashboardBlocksFor(active).syllabusReviewStatus;
      return status ? buildDashboardLink('/syllabuses', { status, pageSize: '5' }) : null;
    },
    openListHref: ({ active }) => {
      const status = dashboardBlocksFor(active).syllabusReviewStatus;
      return buildDashboardLink('/syllabuses', { status: status ?? undefined });
    },
    openRecordHref: id => buildDashboardLink(`/syllabuses/${id}`),
  },
  outputs: {
    label: 'Kê khai nghiên cứu',
    requestPath: () => buildDashboardLink('/research-outputs', { waiting: 'true', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/research-outputs', { waiting: 'true' }),
    openRecordHref: id => buildDashboardLink(`/research-outputs/${id}`),
  },
  'student-projects': {
    label: 'Sinh viên nghiên cứu',
    requestPath: () => buildDashboardLink('/student-projects', { waiting: 'true', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/student-projects', { waiting: 'true' }),
    openRecordHref: id => buildDashboardLink(`/student-projects/${id}`),
  },
  conferences: {
    label: 'Hội thảo khoa học',
    requestPath: () => buildDashboardLink('/conferences', { waiting: 'true', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/conferences', { waiting: 'true' }),
    openRecordHref: id => buildDashboardLink(`/conferences/${id}`),
  },
  'lab-bookings': {
    label: 'Lịch đặt phòng',
    requestPath: () => buildDashboardLink('/labs/bookings', { waiting: 'true', pageSize: '5' }),
    openListHref: () => buildDashboardLink('/lab-bookings', { waiting: 'true' }),
    openRecordHref: id => buildDashboardLink(`/lab-bookings/${id}`),
  },
  'faculty-rules': {
    label: 'Hệ số và định mức',
    requestPath: ({ year }) => (year ? buildDashboardLink('/faculty-rules', { academicYear: year }) : null),
    openListHref: () => buildDashboardLink('/faculty-rules'),
    openRecordHref: () => buildDashboardLink('/faculty-rules'),
  },
};

export function departmentWorkloadHref(year: string, departmentId: string): string {
  return buildDashboardLink('/workloads', { year: year || undefined, departmentId });
}

export function highFailureListHref(semesterId?: string | null): string {
  return buildDashboardLink('/grades', { highFailure: 'true', semesterId: semesterId || undefined });
}

export function highFailureCourseHref(courseId: string, semesterId: string): string {
  return buildDashboardLink(`/grades/${courseId}`, { semesterId });
}

/** The list that says for each person which numbers are missing. */
export function incompleteWorkloadsHref(year: string): string {
  return buildDashboardLink('/workloads', { year: year || undefined, state: 'INCOMPLETE' });
}

export function facultyRulesHref(): string {
  return buildDashboardLink('/faculty-rules');
}

export function myTeachingHref(): string {
  return buildDashboardLink('/my-teaching');
}

/** Every route address a role can follow from its dashboard (in-page `#...` anchors excluded). */
export function dashboardAddressesFor(active: ActiveRole, year: string, departmentId: string): string[] {
  const blocks = dashboardBlocksFor(active);
  const ctx: SourceContext = { active, year };
  const addresses: string[] = [];
  for (const key of blocks.cards) {
    const href = cardMeta[key].openHref(year);
    if (!href.startsWith('#')) addresses.push(href);
  }
  if (blocks.chart) addresses.push(departmentWorkloadHref(year, departmentId), incompleteWorkloadsHref(year));
  if (blocks.cards.some(key => key === 'teaching-hours' || key === 'missing-hours' || key === 'indexed-papers' || key === 'my-workload')) {
    addresses.push(facultyRulesHref());
  }
  for (const key of blocks.alerts) addresses.push(alertSpecs[key].openHref(ctx));
  for (const key of blocks.pending) addresses.push(pendingSpecs[key].openListHref(ctx));
  if (blocks.week) addresses.push(myTeachingHref());
  return [...new Set(addresses)];
}

/** Nobody's hours can be compared yet, so one notice says it better than every bar and card. */
export function lacksAllHours({ faculty, departments }: Pick<DashboardWorkloadPage, 'faculty' | 'departments'>): boolean {
  const places = [...(departments ?? []), ...(faculty ? [faculty] : [])];
  return places.length > 0 && places.every(({ teaching, research }) => teaching.percent === null && research.percent === null);
}
