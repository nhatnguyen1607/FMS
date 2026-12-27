import { researchCategories } from '../../shared/faculty-numbers';
import type { Page } from '../../shared/list-query';
import type { BadgeTone } from '../../shared/StatusBadge';

export const outputStatuses = {
  PENDING: { label: 'Chờ kiểm tra', tone: 'info' },
  VERIFIED: { label: 'Đã xác nhận', tone: 'warning' },
  APPROVED: { label: 'Đã duyệt', tone: 'success' },
  REJECTED: { label: 'Cần bổ sung', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export const categories = researchCategories;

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
  waitingSince: string | null;
  /** This person has to check, approve, or confirm co-author requests on it now. Only filled in on lists. */
  mayDecide: boolean;
  /** Only filled in on the list of the own outputs. Null when the faculty has not approved every number yet. */
  ownHours: number | null;
};
export type OutputCounts = { pending: number; verified: number; approved: number; rejected: number };
export type OutputPage = Page<OutputSummary> & { counts: OutputCounts };

export type Author = { id: string; name: string; departmentName: string | null; role: AuthorRole; hours: number | null };
export type AuthorRequest = { id: string; name: string; departmentName: string | null; role: AuthorRole; requestedAt: string };
export type OwnRequest = { id: string; title: string; declaredBy: string; role: AuthorRole; requestedAt: string };
export type OutputActions = Record<'edit' | 'leave' | 'verify' | 'approve' | 'return' | 'decideAuthors', boolean>;
export type OutputDetail = {
  output: OutputSummary; version: string; fileName: string;
  review: { verifiedBy: string | null; verifiedAt: string | null; approvedBy: string | null; approvedAt: string | null; note: string | null };
  authors: Author[];
  hours: { total: number | null; leadShare: number | null; missing: string[] };
  can: OutputActions;
  requests: AuthorRequest[];
};
export type OutputMatch = {
  id: string; status: OutputStatus; content: OutputContent; declaredBy: string; isOwn: boolean; hasLead: boolean; linkedAuthors: number; isWaiting: boolean;
};

/** The page of a DOI, or null for a project number. */
export function doiAddress(code: string): string | null {
  return /^10\.\d{4,9}\/\S+$/.test(code) ? `https://doi.org/${encodeURI(code)}` : null;
}
