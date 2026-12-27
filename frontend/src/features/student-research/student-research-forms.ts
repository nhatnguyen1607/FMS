import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { findPdfProblem } from '../../shared/pdf-file';
import type { ProjectResult } from '../../shared/student-research-words';
import type { StudentItem } from '../../shared/StudentPicker';
import type { ConferenceDetail, StudentProjectDetail } from './student-research-api';

const minTitleLength = 2;
const maxTitleLength = 300;
const minPlaceLength = 2;
const maxPlaceLength = 200;
const maxMembers = 20;

export function collapseSpaces(text: string): string {
  return text.trim().replace(/\s+/g, ' ');
}

export type ProjectMemberDraft = StudentItem & { isLeader: boolean };

export type ProjectDraft = {
  academicYear: string;
  title: string;
  dueOn: string;
  members: ProjectMemberDraft[];
};

export function emptyProjectDraft(academicYear = ''): ProjectDraft {
  return { academicYear, title: '', dueOn: '', members: [] };
}

export function projectDraftOf(detail: Pick<StudentProjectDetail, 'academicYear' | 'title' | 'dueOn' | 'members'>): ProjectDraft {
  return {
    academicYear: String(detail.academicYear),
    title: detail.title,
    dueOn: detail.dueOn,
    members: detail.members.map(member => ({
      id: member.id,
      code: member.code,
      name: member.name,
      isLeader: member.isLeader,
    })),
  };
}

export function isProjectDirty(initial: ProjectDraft, draft: ProjectDraft, defaultYear: string): boolean {
  const initialYear = initial.academicYear || defaultYear;
  const draftYear = draft.academicYear || defaultYear;
  if (draftYear !== initialYear || draft.title !== initial.title || draft.dueOn !== initial.dueOn) {
    return true;
  }
  if (draft.members.length !== initial.members.length) return true;
  return draft.members.some((member, index) => (
    member.id !== initial.members[index].id || member.isLeader !== initial.members[index].isLeader
  ));
}

export function addProjectMember(
  members: readonly ProjectMemberDraft[],
  student: StudentItem,
): { members: ProjectMemberDraft[]; duplicate: boolean } {
  if (members.some(member => member.id === student.id)) {
    return { members: [...members], duplicate: true };
  }
  return {
    members: [...members, { id: student.id, code: student.code, name: student.name, isLeader: members.length === 0 }],
    duplicate: false,
  };
}

export function removeProjectMember(members: readonly ProjectMemberDraft[], studentId: string): ProjectMemberDraft[] {
  const next = members.filter(member => member.id !== studentId);
  if (next.length > 0 && !next.some(member => member.isLeader)) {
    return next.map((member, index) => ({ ...member, isLeader: index === 0 }));
  }
  return next;
}

export function chooseProjectLeader(members: readonly ProjectMemberDraft[], studentId: string): ProjectMemberDraft[] {
  return members.map(member => ({ ...member, isLeader: member.id === studentId }));
}

function checkMembers(members: readonly ProjectMemberDraft[]): string {
  if (members.length < 1) return 'Hãy thêm ít nhất một sinh viên vào nhóm.';
  if (members.length > maxMembers) return `Nhóm tối đa ${maxMembers} sinh viên.`;
  if (new Set(members.map(member => member.id)).size !== members.length) return 'Mỗi sinh viên chỉ có một lần trong nhóm.';
  return members.filter(member => member.isLeader).length === 1 ? '' : 'Nhóm cần đúng một trưởng nhóm.';
}

export function checkProject(draft: ProjectDraft, today: string): Problems<keyof ProjectDraft> {
  const titleLength = collapseSpaces(draft.title).length;
  return listProblems({
    academicYear: !/^\d{4}$/.test(draft.academicYear) && 'Hãy chọn năm học.',
    title: (titleLength < minTitleLength || titleLength > maxTitleLength) && `Tên đề tài phải từ ${minTitleLength} đến ${maxTitleLength} ký tự.`,
    dueOn: !draft.dueOn ? 'Hãy chọn hạn nghiệm thu.' : draft.dueOn < today && 'Hạn nghiệm thu phải từ hôm nay trở đi.',
    members: checkMembers(draft.members),
  });
}

export function projectCreateBody(draft: ProjectDraft) {
  return {
    academicYear: Number(draft.academicYear),
    title: collapseSpaces(draft.title),
    dueOn: draft.dueOn,
    members: draft.members.map(member => ({ studentId: member.id, isLeader: member.isLeader })),
  };
}

export function projectEditBody(draft: ProjectDraft, version: string) {
  return { ...projectCreateBody(draft), version };
}

export function projectReportBody(file: File, version: string): FormData {
  const form = new FormData();
  form.append('file', file);
  form.append('version', version);
  return form;
}

export function checkPdfField(file: Pick<File, 'name' | 'size'> | null): Problems<'file'> {
  return listProblems({ file: findPdfProblem(file) });
}

export function checkProjectResult(
  result: '' | ProjectResult,
  file: Pick<File, 'name' | 'size'> | null,
): Problems<'result' | 'file'> {
  return listProblems({
    result: result !== 'PASSED' && result !== 'FAILED' && 'Hãy chọn kết quả nghiệm thu.',
    file: findPdfProblem(file),
  });
}

export function projectResultBody(result: ProjectResult, file: File, version: string): FormData {
  const form = new FormData();
  form.append('result', result);
  form.append('file', file);
  form.append('version', version);
  return form;
}

export type CorrectionDraft = { result: ProjectResult; reason: string; file: File | null };

export function checkCorrection(
  { result, reason, file }: CorrectionDraft,
  recorded: ProjectResult,
): Problems<'change' | 'reason' | 'file'> {
  return listProblems({
    change: result === recorded && file === null && 'Hãy đổi kết quả hoặc chọn biên bản mới.',
    reason: reason.trim().length < 2 && 'Hãy nhập lý do sửa kết quả.',
    file: file !== null && findPdfProblem(file),
  });
}

export function correctionBody({ result, reason, file }: CorrectionDraft, version: string): FormData {
  const form = new FormData();
  form.append('result', result);
  form.append('reason', reason.trim());
  form.append('version', version);
  if (file) form.append('file', file);
  return form;
}

export type ConferenceDraft = {
  name: string;
  heldOn: string;
  place: string;
};

export function emptyConferenceDraft(): ConferenceDraft {
  return { name: '', heldOn: '', place: '' };
}

export function conferenceDraftOf(detail: Pick<ConferenceDetail, 'name' | 'heldOn' | 'place'>): ConferenceDraft {
  return { name: detail.name, heldOn: detail.heldOn, place: detail.place };
}

export function isConferenceDirty(
  initial: ConferenceDraft,
  draft: ConferenceDraft,
  file: Pick<File, 'name' | 'size'> | null,
): boolean {
  return draft.name !== initial.name
    || draft.heldOn !== initial.heldOn
    || draft.place !== initial.place
    || file !== null;
}

export function checkConference(
  draft: ConferenceDraft,
  today: string,
  file: Pick<File, 'name' | 'size'> | null,
  mode: 'create' | 'edit',
): Problems<keyof ConferenceDraft | 'file'> {
  const nameLength = collapseSpaces(draft.name).length;
  const placeLength = collapseSpaces(draft.place).length;
  return listProblems({
    name: (nameLength < minTitleLength || nameLength > maxTitleLength) && `Tên hội thảo phải từ ${minTitleLength} đến ${maxTitleLength} ký tự.`,
    heldOn: !draft.heldOn ? 'Hãy chọn ngày tổ chức.' : draft.heldOn < today && 'Ngày tổ chức phải từ hôm nay trở đi.',
    place: (placeLength < minPlaceLength || placeLength > maxPlaceLength) && `Địa điểm phải từ ${minPlaceLength} đến ${maxPlaceLength} ký tự.`,
    file: (mode === 'create' || file !== null) && findPdfProblem(file),
  });
}

export function conferenceFormBody(
  draft: ConferenceDraft,
  options: { mode: 'create' | 'edit'; file: File | null; version?: string },
): FormData {
  const form = new FormData();
  form.append('name', collapseSpaces(draft.name));
  form.append('heldOn', draft.heldOn);
  form.append('place', collapseSpaces(draft.place));
  if (options.mode === 'edit' && options.version) {
    form.append('version', options.version);
  }
  if (options.file) {
    form.append('file', options.file);
  }
  return form;
}

export function proceedingsFormBody(file: File, version: string): FormData {
  const form = new FormData();
  form.append('file', file);
  form.append('version', version);
  return form;
}
