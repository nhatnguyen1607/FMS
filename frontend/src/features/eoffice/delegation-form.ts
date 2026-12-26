import { roleLabels } from '../../shared/roles';
import type { DelegationCover } from './eoffice-api';

export type DelegationDraft = {
  viceDeanId: string;
  startsOn: string;
  endsOn: string;
  covers: DelegationCover;
};

export function emptyDelegationDraft(today: string): DelegationDraft {
  return { viceDeanId: '', startsOn: today, endsOn: today, covers: 'REQUESTS' };
}

export function findDelegationProblem(draft: DelegationDraft, today: string): string {
  if (!draft.viceDeanId) return `Hãy chọn một ${roleLabels.ViceDean} của Khoa.`;
  if (!draft.startsOn) return 'Hãy chọn ngày bắt đầu.';
  if (draft.startsOn < today) return 'Ngày bắt đầu không được trước hôm nay.';
  if (!draft.endsOn) return 'Hãy chọn ngày kết thúc.';
  if (draft.endsOn < draft.startsOn) return 'Ngày kết thúc không được trước ngày bắt đầu.';
  return '';
}
