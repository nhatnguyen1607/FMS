import type { BadgeTone } from './StatusBadge';

/** Used by the advising screens and by the history of student status changes. */
export const studyStatuses = {
  STUDYING: { label: 'Đang học', tone: 'success' },
  EXPELLED: { label: 'Bị buộc thôi học', tone: 'danger' },
  GRADUATED: { label: 'Đã tốt nghiệp', tone: 'neutral' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type StudyStatus = keyof typeof studyStatuses;

export const studyStatusOrder: readonly StudyStatus[] = ['STUDYING', 'EXPELLED', 'GRADUATED'];

export const studyStatusLabels: Record<StudyStatus, string> = {
  STUDYING: studyStatuses.STUDYING.label,
  EXPELLED: studyStatuses.EXPELLED.label,
  GRADUATED: studyStatuses.GRADUATED.label,
};
