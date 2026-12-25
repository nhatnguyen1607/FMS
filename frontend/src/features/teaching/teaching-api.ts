import { formatNumber } from '../../shared/format-number';
import type { Page } from '../../shared/list-query';
import type { BadgeTone } from '../../shared/StatusBadge';

export const planStatuses = {
  DRAFT: { label: 'Bản nháp', tone: 'neutral' },
  DEPT_PROPOSED: { label: 'Chờ duyệt', tone: 'info' },
  DEAN_APPROVED: { label: 'Đã duyệt', tone: 'success' },
  REJECTED: { label: 'Bị từ chối', tone: 'danger' },
  SYNCED_SIS: { label: 'Đã chuyển SIS', tone: 'success' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const languageLabels = { VI: 'Tiếng Việt', EN: 'Tiếng Anh' } as const;
export const classTypeLabels = { STANDARD: 'Lớp thường', CLC: 'Lớp chất lượng cao' } as const;

export const majorFits = {
  MATCH: { label: 'Chuyên môn đạt', tone: 'success' },
  MISMATCH: { label: 'Sai chuyên môn', tone: 'warning' },
  UNKNOWN: { label: 'Chưa có chuyên môn', tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type PlanStatus = keyof typeof planStatuses;
export type Language = keyof typeof languageLabels;
export type ClassType = keyof typeof classTypeLabels;
export type MajorFit = keyof typeof majorFits;

export type Semester = { id: string; code: string; academicYear: number; startsOn: string; endsOn: string };

export type Course = {
  id: string; code: string; name: string; credits: number;
  departmentId: string; departmentName: string; facultyId: string; facultyName: string;
  majorId: string | null; majorName: string | null;
};
export type CoursePage = Page<Course>;
export type Place = { id: string; name: string; facultyId: string };
export type CourseOptions = { departments: Place[] };

export type Plan = {
  id: string; status: PlanStatus;
  departmentId: string; departmentName: string; facultyId: string; facultyName: string;
  semesterId: string; semesterCode: string; academicYear: number;
  submitterName: string | null; submittedAt: string | null;
  reviewerName: string | null; reviewedAt: string | null; reviewNote: string | null;
};

/** The hours are null while the school has not configured them. */
export type PlanTotals = {
  sections: number; unassigned: number; lecturers: number; students: number; hours: number | null; warnings: number;
  /** Sections that differ from the latest data of the training office. */
  schoolChanges: number;
};
export type PlanSummary = { plan: Plan; totals: PlanTotals };
export type PlanPage = Page<PlanSummary>;

export type ClassSession = { weekday: number; firstPeriod: number; lastPeriod: number; room: string };
export type Clash = ClassSession & { classCode: string };
export type SectionCourse = { id: string; code: string; name: string; credits: number; majorId: string | null; majorName: string | null };

export type SectionLecturer = {
  id: string; name: string; inDepartment: boolean; majorFit: MajorFit; overloaded: boolean; overloadReason: string | null;
  hoursVisible: boolean; missingHours: number | null; clash: Clash | null;
};

type ClassInfo = {
  id: string; classCode: string; studentCount: number; language: Language; classType: ClassType;
  course: SectionCourse; sessions: ClassSession[]; convertedHours: number | null;
};
export type Section = ClassInfo & { lecturer: SectionLecturer | null };
export type OwnSection = ClassInfo & { departmentName: string; planStatus: PlanStatus };

/** The sessions are the new timetable, or null when the timetable stayed the same or the section is gone. */
export type SchoolChange = { classCode: string; kind: 'ADDED' | 'CHANGED' | 'REMOVED'; sessions: ClassSession[] | null };

export type PlanDetail = PlanSummary & {
  can: { assign: boolean; submit: boolean; review: boolean; reopen: boolean };
  sections: Section[];
  schoolChanges: SchoolChange[];
};

export type Candidate = {
  id: string; name: string; inDepartment: boolean; majorFit: MajorFit; hoursVisible: boolean; missingHours: number | null;
  clash: Clash | null;
};

export type OwnTeaching = { sections: OwnSection[]; quota: number | null; yearHours: number | null; missingHours: number | null };

/** One reason explains all classes of a lecturer in the plan. */
export function needsReason(section: Section, sections: readonly Section[]): boolean {
  const lecturer = section.lecturer;
  return lecturer !== null && lecturer.overloaded
    && !sections.some(other => other.lecturer?.id === lecturer.id && other.lecturer.overloadReason !== null);
}

export function hasWarning({ lecturer }: Section): boolean {
  return lecturer !== null && (lecturer.overloaded || lecturer.majorFit === 'MISMATCH' || lecturer.clash !== null);
}

/** Says why a plan cannot be submitted yet, or null when nothing on the screen stands in the way. */
export function describeSubmitObstacle({ sections, schoolChanges }: Pick<PlanDetail, 'sections' | 'schoolChanges'>): string | null {
  if (sections.length === 0) return 'Phòng Đào tạo chưa gửi lớp nào của Bộ môn nên chưa thể gửi.';
  const unassigned = sections.filter(section => section.lecturer === null).length;
  if (unassigned > 0) return `Còn ${formatNumber(unassigned)} lớp chưa có giảng viên nên chưa thể gửi.`;
  if (schoolChanges.some(({ kind }) => kind === 'REMOVED')) return 'Còn giảng viên ở lớp Phòng Đào tạo đã bỏ nên chưa thể gửi.';
  if (sections.some(section => section.lecturer?.clash)) return 'Còn giảng viên trùng lịch nên chưa thể gửi.';
  return null;
}
