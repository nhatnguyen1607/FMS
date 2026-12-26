import { advisingEntryKindLabels } from './advising-words';
import type { AdvisingEntryKind } from './advising-words';
import { formatNumber } from '../../shared/format-number';
import type { Page } from '../../shared/list-query';
import { formatDay, semesterName } from '../../shared/semesters';
import type { BadgeTone } from '../../shared/StatusBadge';
import type { StudyStatus } from '../../shared/student-status';

export const entryKinds = {
  CLASS_MEETING: { label: advisingEntryKindLabels.CLASS_MEETING, tone: 'info' },
  COUNSELLING: { label: advisingEntryKindLabels.COUNSELLING, tone: 'warning' },
} as const satisfies Record<AdvisingEntryKind, { label: string; tone: BadgeTone }>;

export const noAdvisedClassesText = 'Bạn chưa là cố vấn của lớp nào. Dữ liệu này do Trường gửi.';
export const singleStudentGradeNotice = 'Ẩn để không lộ điểm của một sinh viên';

export const gradeBucketLabels = [
  '0–<1',
  '1–<2',
  '2–<3',
  '3–<4',
  '4–<5',
  '5–<6',
  '6–<7',
  '7–<8',
  '8–<9',
  '9–10',
] as const;

export const gradeBucketDescriptions = [
  'Từ 0 đến dưới 1',
  'Từ 1 đến dưới 2',
  'Từ 2 đến dưới 3',
  'Từ 3 đến dưới 4',
  'Từ 4 đến dưới 5',
  'Từ 5 đến dưới 6',
  'Từ 6 đến dưới 7',
  'Từ 7 đến dưới 8',
  'Từ 8 đến dưới 9',
  'Từ 9 đến 10',
] as const;

export type NamedRef = { id: string; name: string };
export type ClassRef = { id: string; code: string };
export type StudentRef = { id: string; code: string; name: string };
export type SemesterRef = { id: string; code: string };
export type CourseRef = { id: string; code: string; name: string };

export type ClassWarnings = {
  semester: SemesterRef;
  warned: number;
};

export type ClassAdviserSummary = {
  id: string;
  name: string;
  department: string | null;
};

export type StudentClassSummary = {
  id: string;
  code: string;
  cohort: number;
  faculty: NamedRef;
  adviser: ClassAdviserSummary | null;
  studentCount: number;
  meetings: number;
  counselled: number;
  warnings: ClassWarnings | null;
  warningsMissing: boolean;
};

export type ClassesCounts = {
  withAdviser: number;
  withoutAdviser: number;
  warned: number | null;
  warnedClasses: number | null;
};

export type ClassesPage = Page<StudentClassSummary> & {
  semester: SemesterRef | null;
  counts: ClassesCounts;
};

export type ClassAdviserPeriod = {
  id: string;
  name: string;
  startsOn: string;
  endsOn: string | null;
};

export type ClassActions = {
  canWrite: boolean;
  canSeeResults: boolean;
};

export type StudentClassDetail = StudentClassSummary & {
  semester: SemesterRef | null;
  advisers: ClassAdviserPeriod[];
  actions: ClassActions;
};

export type StudentResultSummary = {
  id: string;
  code: string;
  name: string;
  class: ClassRef | null;
  status: StudyStatus;
  averageScore: number | null;
  earnedCredits: number | null;
  warningLevel: number | null;
  failedCourses: number;
  lastCounselledOn: string | null;
};

export type StudentResultsCounts = {
  students: number;
  warned: number;
  failed: number;
};

export type StudentResultsPage = Page<StudentResultSummary> & {
  semester: SemesterRef | null;
  counts: StudentResultsCounts;
};

export type StudentCourseResult = {
  course: { code: string; name: string; credits: number };
  classCode: string;
  score: number;
  passed: boolean;
};

export type StudentSemesterDetail = {
  semester: SemesterRef;
  averageScore: number | null;
  earnedCredits: number | null;
  warningLevel: number | null;
  results: StudentCourseResult[];
};

export type StudentStatusInfo = {
  code: StudyStatus;
  decidedOn: string | null;
  semester: SemesterRef | null;
};

export type StudentActions = {
  canCounsel: boolean;
};

export type StudentDetail = {
  id: string;
  code: string;
  name: string;
  class: ClassRef | null;
  adviser: NamedRef | null;
  status: StudentStatusInfo;
  actions: StudentActions;
  semesters: StudentSemesterDetail[];
};

export type ScholarshipItem = {
  id: string;
  cohort: number;
  program: string;
  number: number;
  student: StudentRef;
  classCode: string;
  averageScore: number;
  conductScore: number;
  rank: string;
  note: string | null;
};

export type ScholarshipsCounts = {
  students: number;
};

export type ScholarshipsChoices = {
  cohorts: number[];
  ranks: string[];
};

export type ScholarshipsPage = Page<ScholarshipItem> & {
  semester: SemesterRef | null;
  counts: ScholarshipsCounts;
  choices: ScholarshipsChoices;
};

export type ScholarshipProgramGroup = {
  key: string;
  program: string;
  items: ScholarshipItem[];
};

export type ScholarshipCohortGroup = {
  key: string;
  cohort: number;
  programs: ScholarshipProgramGroup[];
};

export type GradeStats = {
  results: number;
  average: number | null;
  failed: number | null;
  failedPercent: number | null;
  buckets: number[] | null;
  highFailure: boolean | null;
};

export type CourseGradeSummary = GradeStats & {
  course: CourseRef;
  department: NamedRef;
};

export type GradesCounts = {
  courses: number;
  highFailure: number;
};

export type GradesPage = Page<CourseGradeSummary> & {
  semester: SemesterRef | null;
  counts: GradesCounts;
};

export type SectionGradeSummary = GradeStats & {
  classCode: string;
};

export type CourseGradeDetail = CourseGradeSummary & {
  semester: SemesterRef | null;
  sections: SectionGradeSummary[];
};

export type AdvisingEntrySummary = {
  id: string;
  class: ClassRef;
  kind: AdvisingEntryKind;
  heldOn: string;
  student: StudentRef | null;
  content: string;
  followUp: string | null;
  hasFile: boolean;
  writtenBy: NamedRef;
  createdAt: string;
  updatedAt: string | null;
};

export type EntriesCounts = {
  meetings: number;
  counselling: number;
};

export type EntriesPage = Page<AdvisingEntrySummary> & {
  counts: EntriesCounts;
};

export type EntryFile = {
  name: string;
  size: number;
};

export type EntryVersion = {
  replacedAt: string;
  heldOn: string;
  student: StudentRef | null;
  content: string;
  followUp: string | null;
  fileName: string | null;
};

export type AdvisingEntryDetail = AdvisingEntrySummary & {
  version: string;
  file: EntryFile | null;
  actions: { canEdit: boolean; canSeeResults: boolean };
  versions: EntryVersion[];
};

export type EntryCreateResult = {
  id: string;
};

const scoreFormatter = new Intl.NumberFormat('vi-VN', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function describeClassWarnings(
  warnings: ClassWarnings | null,
  warningsMissing: boolean,
): { text: string; tone: 'warning' | 'muted' } {
  if (warningsMissing) return { text: 'Chưa nhận danh sách', tone: 'muted' };
  if (!warnings) return { text: '—', tone: 'muted' };
  if (warnings.warned === 0) return { text: 'Không có', tone: 'muted' };
  return {
    text: formatNumber(warnings.warned),
    tone: 'warning',
  };
}

export function formatCounselled(counselled: number, studentCount: number): string {
  return `${formatNumber(counselled)}/${formatNumber(studentCount)}`;
}

export function formatStatusDetails(status: Pick<StudentStatusInfo, 'decidedOn' | 'semester'>): string | null {
  const parts: string[] = [];
  if (status.decidedOn) parts.push(formatDay(status.decidedOn));
  if (status.semester) parts.push(semesterName(status.semester.code));
  return parts.length > 0 ? parts.join(' · ') : null;
}

export function formatScore(value: number): string {
  return scoreFormatter.format(value);
}

/** Groups consecutive rows by cohort and program in file order so every page repeats its headings. */
export function groupScholarships(items: readonly ScholarshipItem[]): ScholarshipCohortGroup[] {
  const cohorts: ScholarshipCohortGroup[] = [];
  for (const item of items) {
    let cohortGroup = cohorts.at(-1);
    if (!cohortGroup || cohortGroup.cohort !== item.cohort) {
      cohortGroup = { key: `${item.cohort}:${cohorts.length}`, cohort: item.cohort, programs: [] };
      cohorts.push(cohortGroup);
    }
    let programGroup = cohortGroup.programs.at(-1);
    if (!programGroup || programGroup.program !== item.program) {
      programGroup = { key: `${cohortGroup.key}:${item.program}:${cohortGroup.programs.length}`, program: item.program, items: [] };
      cohortGroup.programs.push(programGroup);
    }
    programGroup.items.push(item);
  }
  return cohorts;
}

export function warningsSemesterOf(items: readonly Pick<StudentClassSummary, 'warnings'>[]): SemesterRef | null {
  return items.find(item => item.warnings !== null)?.warnings?.semester ?? null;
}

export function describeWarningLevel(
  level: number | null,
): { text: string; tone: 'danger' | 'warning' | 'success' | 'muted' } {
  if (level === null) return { text: 'Chưa có', tone: 'muted' };
  if (level === 0) return { text: 'Không có', tone: 'success' };
  return {
    text: `Cảnh báo mức ${formatNumber(level)}`,
    tone: level >= 2 ? 'danger' : 'warning',
  };
}

export function formatSummaryValue(value: number | null): string {
  return value === null ? 'Chưa có' : formatNumber(value);
}

export function formatAdviserPeriod(startsOn: string, endsOn: string | null, today: string): string {
  if (endsOn) return `${formatDay(startsOn)} – ${formatDay(endsOn)}`;
  return startsOn > today ? `Từ ${formatDay(startsOn)}` : `Từ ${formatDay(startsOn)} đến nay`;
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${formatNumber(bytes)} B`;
  if (bytes < 1024 * 1024) return `${formatNumber(Math.round(bytes / 102.4) / 10)} KB`;
  return `${formatNumber(Math.round(bytes / (1024 * 102.4)) / 10)} MB`;
}

export function bucketPercentages(buckets: readonly number[]): number[] {
  const max = Math.max(...buckets, 1);
  return buckets.map(count => Math.round((count / max) * 100));
}
