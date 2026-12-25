import type { BadgeTone } from './StatusBadge';

/** The way of a proposal of a department: written, sent to the Dean, then approved or rejected. */
export const reviewStatuses = {
  DRAFT: { label: 'Bản nháp', tone: 'neutral' },
  DEPT_PROPOSED: { label: 'Chờ duyệt', tone: 'info' },
  DEAN_APPROVED: { label: 'Đã duyệt', tone: 'success' },
  REJECTED: { label: 'Bị từ chối', tone: 'danger' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type ReviewStatus = keyof typeof reviewStatuses;
