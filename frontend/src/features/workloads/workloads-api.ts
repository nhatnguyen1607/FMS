import { exportPath, listPath } from '../../shared/list-query';
import type { Page } from '../../shared/list-query';
import type { BadgeTone } from '../../shared/StatusBadge';

export type RuleValue = { code: string; min: number | null; max: number | null; value: number };
export type FacultyRule = { rule: RuleValue; approvedAt: string | null; approvedBy: string | null };
export type RuleSheet = {
  facultyId: string; academicYear: number; version: string | null; rules: FacultyRule[]; isClosed: boolean; canEdit: boolean; canApprove: boolean;
};

export const workloadStates = {
  INCOMPLETE: { label: 'Chưa đủ số liệu', tone: 'warning' },
  BELOW: { label: 'Còn thiếu giờ', tone: 'danger' },
  MET: { label: 'Đủ giờ', tone: 'success' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const parts = { TEACHING: 'Giảng dạy', THESIS: 'Hướng dẫn khóa luận', RESEARCH: 'Nghiên cứu' } as const;

export type WorkloadState = keyof typeof workloadStates;
export type WorkloadPart = keyof typeof parts;
export type WorkloadNumbers = Record<
  'teachingQuota' | 'reductionHours' | 'researchQuota' | 'teachingHours' | 'thesisHours' | 'researchHours' | 'overtimeHours', number | null>;

export type WorkloadRow = {
  person: { id: string; name: string; staffCode: string | null; departmentId: string | null; department: string | null };
  state: WorkloadState; missingHours: number | null; missing: string[];
  /** Null for a department head, who may not see quotas. */
  numbers: WorkloadNumbers | null;
};
export type YearState = { closedAt: string | null; closedBy: string | null; problems: string[] };
export type WorkloadPage = Page<WorkloadRow> & { counts: { incomplete: number; below: number; met: number }; year: YearState | null };

export type OwnItem = { part: WorkloadPart; recordId: string; title: string; detail: string; hours: number | null; missing: string[] };
export type OwnWorkload = {
  academicYear: number; state: WorkloadState; missingHours: number | null; missing: string[]; numbers: WorkloadNumbers; closedAt: string | null; items: OwnItem[];
};

/** A null year means that the person has not chosen one yet, so the current year is shown. */
export type WorkloadsQuery = { year: string | null; search: string; departmentId: string; state: '' | WorkloadState; page: number };

export const emptyWorkloadsQuery: WorkloadsQuery = { year: null, search: '', departmentId: '', state: '', page: 1 };

/** Null as long as no year is known. */
export function workloadsPath({ year, page, ...filters }: WorkloadsQuery, currentYear: string): string | null {
  const academicYear = year ?? currentYear;
  return academicYear ? listPath('/workloads', { academicYear, ...filters }, page) : null;
}

export function workloadsExportPath({ year, page, ...filters }: WorkloadsQuery, currentYear: string): string | null {
  const academicYear = year ?? currentYear;
  return academicYear ? exportPath('/workloads/export', { academicYear, ...filters }) : null;
}

export function hasFilters({ search, departmentId, state }: WorkloadsQuery): boolean {
  return search !== '' || departmentId !== '' || state !== '';
}
