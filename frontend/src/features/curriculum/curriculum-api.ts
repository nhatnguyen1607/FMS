import type { Page } from '../../shared/list-query';
import { roleLabels } from '../../shared/roles';
import type { BadgeTone } from '../../shared/StatusBadge';

export type ProgramSummary = {
  id: string; code: string; name: string; majorName: string; facultyId: string; facultyName: string;
  firstCohort: number; lastCohort: number | null; courses: number; outcomes: number;
};
export type PlannedCourse = { code: string; name: string; credits: number; departmentName: string; knowledgeBlock: string; plannedSemester: number | null };
export type ProgramDetail = { program: ProgramSummary; courses: PlannedCourse[]; outcomes: { code: string; content: string }[] };

const trainingViceDean = `${roleLabels.ViceDean} Đào tạo`;

export const syllabusStatuses = {
  NONE: { label: 'Chưa có', tone: 'neutral' },
  DRAFT: { label: 'Đang soạn', tone: 'info' },
  HEAD_REVIEW: { label: `Chờ ${roleLabels.DepartmentHead}`, tone: 'warning' },
  VICE_DEAN_REVIEW: { label: `Chờ ${trainingViceDean}`, tone: 'warning' },
  DEAN_REVIEW: { label: `Chờ ${roleLabels.Dean}`, tone: 'warning' },
  APPROVED: { label: 'Đã duyệt', tone: 'success' },
  RETURNED: { label: 'Bị trả lại', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type SyllabusStatus = keyof typeof syllabusStatuses;
export type CourseSummary = {
  id: string; code: string; name: string; departmentName: string; facultyName: string; status: SyllabusStatus;
  approvedVersion: number | null; approvedAt: string | null; isOutdated: boolean;
};
export type CoursePage = Page<CourseSummary> & { counts: Record<SyllabusStatus, number> };

export type ProgramOutcome = { id: string; code: string; content: string; isCurrent: boolean };
export type CourseProgram = { id: string; code: string; name: string; majorName: string; firstCohort: number; outcomes: ProgramOutcome[] };
export type CourseOutcome = { code: string; content: string; links: string[] };
export type SyllabusActions = Record<'edit' | 'submit' | 'approve' | 'return', boolean>;
export type HistoryStep = { action: string; step: string | null; by: string | null; at: string; reason: string | null };
export type SyllabusVersion = {
  id: string; versionNo: number; status: Exclude<SyllabusStatus, 'NONE'>; changeNote: string | null; fileName: string; writtenBy: string;
  returnReason: string | null; version: string; outcomes: CourseOutcome[]; outdatedLinks: number; history: HistoryStep[]; can: SyllabusActions;
};
export type CourseDetail = {
  course: { id: string; code: string; name: string; credits: number; departmentName: string; facultyName: string };
  canCreate: boolean; programs: CourseProgram[]; versions: SyllabusVersion[];
};

const reviewers: Record<string, string> = { HEAD_REVIEW: roleLabels.DepartmentHead, VICE_DEAN_REVIEW: trainingViceDean, DEAN_REVIEW: roleLabels.Dean };

export function describeStep({ action, step }: Pick<HistoryStep, 'action' | 'step'>): string {
  if (action === 'syllabus.created') return 'Tạo bản nháp';
  if (action === 'syllabus.submitted') return 'Gửi duyệt';
  return `${reviewers[step ?? ''] ?? 'Người duyệt'} ${action === 'syllabus.approved' ? 'duyệt' : 'trả lại'}`;
}

/** The years of admission a programme is for, for example "2024 đến 2026". */
export function describeCohorts({ firstCohort, lastCohort }: Pick<ProgramSummary, 'firstCohort' | 'lastCohort'>): string {
  if (lastCohort === null) return `Từ ${firstCohort}`;
  return lastCohort === firstCohort ? String(firstCohort) : `${firstCohort} đến ${lastCohort}`;
}

/** The courses by block of knowledge, in the order the blocks first appear. */
export function groupByBlock(courses: readonly PlannedCourse[]): { block: string; courses: PlannedCourse[] }[] {
  const blocks = [...new Set(courses.map(course => course.knowledgeBlock))];
  return blocks.map(block => ({ block, courses: courses.filter(course => course.knowledgeBlock === block) }));
}
