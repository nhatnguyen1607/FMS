import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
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

export function checkDelegation({ viceDeanId, startsOn, endsOn }: DelegationDraft, today: string): Problems<'viceDeanId' | 'startsOn' | 'endsOn'> {
  return listProblems({
    viceDeanId: !viceDeanId && `Hãy chọn một ${roleLabels.ViceDean} của Khoa.`,
    startsOn: !startsOn ? 'Hãy chọn ngày bắt đầu.' : startsOn < today && 'Ngày bắt đầu không được trước hôm nay.',
    endsOn: !endsOn ? 'Hãy chọn ngày kết thúc.' : endsOn < startsOn && 'Ngày kết thúc không được trước ngày bắt đầu.',
  });
}
