import type { Page } from '../../shared/list-query';
import type { BadgeTone } from '../../shared/StatusBadge';

export const outputStatuses = {
  PENDING: { label: 'Chờ kiểm tra', tone: 'info' },
  VERIFIED: { label: 'Đã xác nhận', tone: 'warning' },
  APPROVED: { label: 'Đã duyệt', tone: 'success' },
  REJECTED: { label: 'Cần bổ sung', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const categories = {
  ISI_Q12: 'Bài báo ISI Q1, Q2',
  ISI_Q34: 'Bài báo ISI Q3, Q4',
  SCOPUS: 'Bài báo Scopus',
  DOMESTIC: 'Bài báo trong nước',
  PROJECT: 'Đề tài',
  BOOK: 'Giáo trình',
} as const;

export const authorRoles = { FIRST_CORR: 'Tác giả chính hoặc liên hệ', CO_AUTHOR: 'Đồng tác giả' } as const;

export type OutputStatus = keyof typeof outputStatuses;
export type Category = keyof typeof categories;
export type AuthorRole = keyof typeof authorRoles;
export type Department = { id: string; name: string; facultyId: string };

export type OutputContent = {
  academicYear: number; category: Category; title: string; doiOrCode: string | null; issnIsbn: string | null; totalAuthors: number;
};
export type OutputSummary = {
  id: string; status: OutputStatus; content: OutputContent; declaredBy: { id: string; name: string }; facultyId: string | null; facultyName: string | null;
  authors: string[]; ownRole: AuthorRole | null; declaredAt: string;
  /** Only filled in on the list of the own outputs. Null when the faculty has not approved every number yet. */
  ownHours: number | null;
};
export type OutputCounts = { pending: number; verified: number; approved: number; rejected: number };
export type OutputPage = Page<OutputSummary> & { counts: OutputCounts };

export type Author = { id: string; name: string; departmentName: string | null; role: AuthorRole; hours: number | null };
export type OutputActions = Record<'edit' | 'leave' | 'verify' | 'approve' | 'return', boolean>;
export type OutputDetail = {
  output: OutputSummary; version: string; fileName: string;
  review: { verifiedBy: string | null; verifiedAt: string | null; approvedBy: string | null; approvedAt: string | null; note: string | null };
  authors: Author[];
  hours: { total: number | null; leadShare: number | null; missing: string[] };
  can: OutputActions;
};
export type OutputMatch = { id: string; status: OutputStatus; content: OutputContent; declaredBy: string; isOwn: boolean; hasLead: boolean; linkedAuthors: number };

const hoursCodePrefix = 'RESEARCH_HOURS_';

/** The name of a number that the faculty still has to approve. */
export function nameMissingNumber(code: string): string {
  const category = code.slice(hoursCodePrefix.length);
  return code.startsWith(hoursCodePrefix) && category in categories
    ? `Số giờ cho loại ${categories[category as Category]}`
    : 'Tỷ lệ giờ của tác giả chính';
}

/** The page of a DOI, or null for a project number. */
export function doiAddress(code: string): string | null {
  return /^10\.\d{4,9}\/\S+$/.test(code) ? `https://doi.org/${encodeURI(code)}` : null;
}
