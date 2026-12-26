import { roleLabels } from './roles';
import type { BadgeTone } from './StatusBadge';

/** Used by the student research and conference screens and by the history of these records. */
export const studentResearchStates = {
  RETURNED: { label: 'Bị trả lại', tone: 'danger' },
  ENDORSING: { label: `Chờ ${roleLabels.ViceDean}`, tone: 'warning' },
  APPROVING: { label: `Chờ ${roleLabels.Dean}`, tone: 'warning' },
  IN_PROGRESS: { label: 'Đang thực hiện', tone: 'info' },
  SUBMITTED: { label: 'Chờ nghiệm thu', tone: 'warning' },
  PASSED: { label: 'Đạt', tone: 'success' },
  FAILED: { label: 'Không đạt', tone: 'danger' },
  APPROVED: { label: 'Đã duyệt', tone: 'success' },
} as const satisfies Record<string, { label: string; tone: BadgeTone }>;

export type StudentResearchState = keyof typeof studentResearchStates;
export type ProjectState = Exclude<StudentResearchState, 'APPROVED'>;
export type ConferenceState = 'RETURNED' | 'ENDORSING' | 'APPROVING' | 'APPROVED';
export type ProjectResult = 'PASSED' | 'FAILED';

export const studentResearchStateLabels: Record<StudentResearchState, string> = {
  RETURNED: studentResearchStates.RETURNED.label,
  ENDORSING: studentResearchStates.ENDORSING.label,
  APPROVING: studentResearchStates.APPROVING.label,
  IN_PROGRESS: studentResearchStates.IN_PROGRESS.label,
  SUBMITTED: studentResearchStates.SUBMITTED.label,
  PASSED: studentResearchStates.PASSED.label,
  FAILED: studentResearchStates.FAILED.label,
  APPROVED: studentResearchStates.APPROVED.label,
};

export const directDeanApprovalNotice = `Không có ${roleLabels.ViceDean} mảng Nghiên cứu khác để duyệt sơ bộ nên ${roleLabels.Dean} duyệt trực tiếp.`;
