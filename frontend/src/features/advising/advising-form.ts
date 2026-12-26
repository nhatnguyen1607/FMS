import type { AdvisingEntryKind } from './advising-words';
import { findPdfProblem } from '../../shared/pdf-file';
import type { AdvisingEntryDetail, StudentRef } from './advising-api';

const minContentLength = 2;
const maxContentLength = 5000;
const minFollowUpLength = 2;
const maxFollowUpLength = 2000;

export type EntryDraft = {
  classId: string;
  kind: AdvisingEntryKind;
  heldOn: string;
  student: StudentRef | null;
  content: string;
  followUp: string;
};

export function emptyEntryDraft(
  today: string,
  initial: { classId?: string; kind?: AdvisingEntryKind; student?: StudentRef | null } = {},
): EntryDraft {
  return {
    classId: initial.classId ?? '',
    kind: initial.kind ?? 'CLASS_MEETING',
    heldOn: today,
    student: initial.kind === 'COUNSELLING' ? (initial.student ?? null) : null,
    content: '',
    followUp: '',
  };
}

export function entryDraftOf(
  detail: Pick<AdvisingEntryDetail, 'class' | 'kind' | 'heldOn' | 'student' | 'content' | 'followUp'>,
): EntryDraft {
  return {
    classId: detail.class.id,
    kind: detail.kind,
    heldOn: detail.heldOn,
    student: detail.student,
    content: detail.content,
    followUp: detail.followUp ?? '',
  };
}

export function isEntryDirty(
  initial: EntryDraft,
  draft: EntryDraft,
  file: Pick<File, 'name' | 'size'> | null,
  removeFile: boolean,
): boolean {
  return draft.classId !== initial.classId
    || draft.kind !== initial.kind
    || draft.heldOn !== initial.heldOn
    || (draft.student?.id ?? null) !== (initial.student?.id ?? null)
    || draft.content !== initial.content
    || draft.followUp !== initial.followUp
    || file !== null
    || removeFile;
}

export function findEntryProblem(
  draft: EntryDraft,
  today: string,
  file: Pick<File, 'name' | 'size'> | null,
): string {
  if (!draft.classId) return 'Hãy chọn lớp sinh viên.';
  if (!draft.heldOn) return 'Hãy chọn ngày thực hiện.';
  if (draft.heldOn > today) return 'Ngày ghi nhận không được sau hôm nay.';
  if (draft.kind === 'COUNSELLING' && !draft.student) return 'Hãy chọn sinh viên thuộc lớp.';
  const contentLength = draft.content.trim().length;
  if (contentLength < minContentLength || contentLength > maxContentLength) {
    return `Nội dung phải từ ${minContentLength} đến ${maxContentLength} ký tự.`;
  }
  const followUpLength = draft.followUp.trim().length;
  if (followUpLength > 0 && (followUpLength < minFollowUpLength || followUpLength > maxFollowUpLength)) {
    return `Hướng xử lý phải từ ${minFollowUpLength} đến ${maxFollowUpLength} ký tự, hoặc để trống.`;
  }
  return file ? findPdfProblem(file) : '';
}

export function entryFormBody(
  draft: EntryDraft,
  options: {
    mode: 'create' | 'edit';
    file: File | null;
    removeFile?: boolean;
    version?: string;
  },
): FormData {
  const form = new FormData();
  if (options.mode === 'create') {
    form.append('classId', draft.classId);
    form.append('kind', draft.kind);
  }
  form.append('heldOn', draft.heldOn);
  if (draft.kind === 'COUNSELLING' && draft.student) {
    form.append('studentId', draft.student.id);
  }
  form.append('content', draft.content.trim());
  const followUp = draft.followUp.trim();
  if (followUp !== '') {
    form.append('followUp', followUp);
  }
  if (options.mode === 'edit') {
    if (options.version) form.append('version', options.version);
    if (options.removeFile && !options.file) form.append('removeFile', 'true');
  }
  if (options.file) {
    form.append('file', options.file);
  }
  return form;
}
