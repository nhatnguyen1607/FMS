import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { directDeanApprovalNotice, studentResearchStateLabels, studentResearchStates } from '../../shared/student-research-words';
import {
  canCreateConference,
  canDecideConferences,
  canDecideProjects,
  canSeeStudentResearch,
  canFilterProjectsByDepartment,
  canFilterProjectsByMine,
  canRegisterProject,
  canSeeOtherProjects,
  canSeeUnapprovedConferences,
} from './student-research-access';
import { readStudentResearchAddress, studentResearchAddress } from './student-research-address';
import {
  addProjectMember,
  chooseProjectLeader,
  collapseSpaces,
  conferenceDraftOf,
  conferenceFormBody,
  emptyConferenceDraft,
  emptyProjectDraft,
  checkConference,
  checkCorrection,
  checkPdfField,
  checkProject,
  checkProjectResult,
  isConferenceDirty,
  isProjectDirty,
  proceedingsFormBody,
  projectCreateBody,
  projectDraftOf,
  projectEditBody,
  projectReportBody,
  projectResultBody,
  correctionBody,
  removeProjectMember,
} from './student-research-forms';
import {
  conferencesPath,
  emptyConferencesQuery,
  emptyProjectsQuery,
  isInvalidDateRange,
  projectsPath,
  toggleConferenceState,
  toggleProjectGroup,
} from './student-research-query';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';

const projectId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const studentA = { id: '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e11', code: 'MAU-SV01', name: 'Sinh viên mẫu 01' };
const studentB = { id: '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e12', code: 'MAU-SV02', name: 'Sinh viên mẫu 02' };
const studentC = { id: '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e13', code: 'MAU-SV03', name: 'Sinh viên mẫu 03' };
const pdf = new File(['%PDF-1.4'], 'bao-cao.pdf', { type: 'application/pdf' });

describe('student research words', () => {
  test('defines Vietnamese labels for every state and the direct Dean approval notice', () => {
    expect(studentResearchStateLabels).toEqual({
      RETURNED: 'Bị trả lại',
      ENDORSING: 'Chờ Phó Trưởng khoa',
      APPROVING: 'Chờ Trưởng khoa',
      IN_PROGRESS: 'Đang thực hiện',
      SUBMITTED: 'Chờ nghiệm thu',
      PASSED: 'Đạt',
      FAILED: 'Không đạt',
      APPROVED: 'Đã duyệt',
    });
    expect(Object.keys(studentResearchStates)).toEqual(Object.keys(studentResearchStateLabels));
    expect(directDeanApprovalNotice).toBe('Không có Phó Trưởng khoa mảng Nghiên cứu khác để duyệt sơ bộ nên Trưởng khoa duyệt trực tiếp.');
  });
});

describe('student research access', () => {
  const admin = { role: 'Admin', portfolio: null } as const;
  const dean = { role: 'Dean', portfolio: null } as const;
  const research = { role: 'ViceDean', portfolio: 'research' } as const;
  const training = { role: 'ViceDean', portfolio: 'training' } as const;
  const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
  const noPortfolio = { role: 'ViceDean', portfolio: null } as const;
  const head = { role: 'DepartmentHead', portfolio: null } as const;
  const secretary = { role: 'Secretary', portfolio: null } as const;
  const lecturer = { role: 'Lecturer', portfolio: null } as const;

  test('checks role and portfolio rules for projects and conferences', () => {
    expect([lecturer, head, research, training, facilities, noPortfolio].every(canRegisterProject)).toBe(true);
    expect([admin, dean, secretary].some(canRegisterProject)).toBe(false);

    expect([dean, secretary, head, research].every(canSeeOtherProjects)).toBe(true);
    expect([lecturer, training, facilities, noPortfolio].some(canSeeOtherProjects)).toBe(false);

    expect([head, research].every(canFilterProjectsByMine)).toBe(true);
    expect([admin, dean, secretary, lecturer, training, facilities, noPortfolio].some(canFilterProjectsByMine)).toBe(false);

    expect([dean, secretary, research].every(canFilterProjectsByDepartment)).toBe(true);
    expect([head, lecturer, training, facilities, noPortfolio].some(canFilterProjectsByDepartment)).toBe(false);

    expect([admin].some(active => canSeeStudentResearch(active) || canSeeOtherProjects(active) || canFilterProjectsByDepartment(active) || canSeeUnapprovedConferences(active))).toBe(false);
    expect([dean, research, training, head, secretary, lecturer].every(canSeeStudentResearch)).toBe(true);

    expect([dean, secretary, research].every(canSeeUnapprovedConferences)).toBe(true);
    expect([head, lecturer, training, facilities, noPortfolio].some(canSeeUnapprovedConferences)).toBe(false);

    expect(canCreateConference(secretary)).toBe(true);
    expect([admin, dean, research, training, head, lecturer].some(canCreateConference)).toBe(false);

    expect([dean, secretary, research].every(canDecideProjects)).toBe(true);
    expect([admin, training, facilities, noPortfolio, head, lecturer].some(canDecideProjects)).toBe(false);

    expect([dean, research].every(canDecideConferences)).toBe(true);
    expect([admin, secretary, training, facilities, noPortfolio, head, lecturer].some(canDecideConferences)).toBe(false);
  });
});

describe('student research addresses', () => {
  test('reads and formats project and conference addresses', () => {
    expect(readStudentResearchAddress('/student-projects')).toEqual({ area: 'student-projects', id: null });
    expect(readStudentResearchAddress('/student-projects/')).toEqual({ area: 'student-projects', id: null });
    expect(readStudentResearchAddress(`/student-projects/${projectId}`)).toEqual({ area: 'student-projects', id: projectId });
    expect(readStudentResearchAddress('/student-projects/invalid')).toEqual({ area: 'student-projects', id: null });

    expect(readStudentResearchAddress('/conferences')).toEqual({ area: 'conferences', id: null });
    expect(readStudentResearchAddress(`/conferences/${projectId}/`)).toEqual({ area: 'conferences', id: projectId });
    expect(readStudentResearchAddress('/conferences/invalid')).toEqual({ area: 'conferences', id: null });
    expect(readStudentResearchAddress('/research-outputs')).toBeNull();

    expect(studentResearchAddress({ area: 'student-projects', id: null })).toBe('/student-projects');
    expect(studentResearchAddress({ area: 'student-projects', id: projectId })).toBe(`/student-projects/${projectId}`);
    expect(studentResearchAddress({ area: 'conferences', id: null })).toBe('/conferences');
    expect(studentResearchAddress({ area: 'conferences', id: projectId })).toBe(`/conferences/${projectId}`);
  });
});

describe('student research queries', () => {
  test('builds project list paths and toggles strip filters', () => {
    expect(projectsPath(emptyProjectsQuery)).toBe('/student-projects?page=1&pageSize=20');
    expect(projectsPath({
      ...emptyProjectsQuery,
      search: 'AI',
      academicYear: '2026',
      mine: 'true',
      waiting: 'true',
      state: 'WAITING',
      departmentId: projectId,
      page: 2,
    })).toBe(`/student-projects?search=AI&academicYear=2026&mine=true&waiting=true&departmentId=${projectId}&state=WAITING&page=2&pageSize=20`);

    expect(toggleProjectGroup(emptyProjectsQuery, { state: 'WAITING' })).toEqual({ state: 'WAITING', overdue: '' });
    expect(toggleProjectGroup({ ...emptyProjectsQuery, state: 'WAITING' }, { state: 'WAITING' })).toEqual({ state: '', overdue: '' });
    expect(toggleProjectGroup({ ...emptyProjectsQuery, state: 'IN_PROGRESS' }, { overdue: 'true' })).toEqual({ state: '', overdue: 'true' });
    expect(toggleProjectGroup({ ...emptyProjectsQuery, overdue: 'true' }, { overdue: 'true' })).toEqual({ state: '', overdue: '' });
  });

  test('builds conference list paths, toggles state and rejects invalid date range', () => {
    expect(conferencesPath(emptyConferencesQuery)).toBe('/conferences?page=1&pageSize=20');
    expect(conferencesPath({
      ...emptyConferencesQuery,
      search: 'VKU',
      state: 'WITH_PROCEEDINGS',
      waiting: 'true',
      from: '2026-01-01',
      to: '2026-12-31',
    })).toBe('/conferences?search=VKU&state=WITH_PROCEEDINGS&waiting=true&from=2026-01-01&to=2026-12-31&page=1&pageSize=20');

    expect(isInvalidDateRange({ from: '2026-12-31', to: '2026-01-01' })).toBe(true);
    expect(conferencesPath({ ...emptyConferencesQuery, from: '2026-12-31', to: '2026-01-01' })).toBeNull();
    expect(toggleConferenceState(emptyConferencesQuery, 'APPROVED')).toBe('APPROVED');
    expect(toggleConferenceState({ ...emptyConferencesQuery, state: 'APPROVED' }, 'APPROVED')).toBe('');
  });
});

describe('project form and dialogs', () => {
  const today = '2026-12-26';

  test('manages members, duplicates and leader selection', () => {
    const first = addProjectMember([], studentA);
    expect(first.duplicate).toBe(false);
    expect(first.members).toEqual([{ ...studentA, isLeader: true }]);

    const duplicate = addProjectMember(first.members, studentA);
    expect(duplicate.duplicate).toBe(true);
    expect(duplicate.members).toHaveLength(1);

    const second = addProjectMember(first.members, studentB);
    expect(second.members).toEqual([
      { ...studentA, isLeader: true },
      { ...studentB, isLeader: false },
    ]);

    const switched = chooseProjectLeader(second.members, studentB.id);
    expect(switched.map(member => member.isLeader)).toEqual([false, true]);

    const third = addProjectMember(switched, studentC).members;
    const afterRemovingLeader = removeProjectMember(third, studentB.id);
    expect(afterRemovingLeader).toEqual([
      { ...studentA, isLeader: true },
      { ...studentC, isLeader: false },
    ]);
  });

  test('validates project drafts and detects unsaved changes', () => {
    expect(collapseSpaces('  Đề   tài   AI  ')).toBe('Đề tài AI');
    const initial = emptyProjectDraft();
    expect(isProjectDirty(initial, { ...initial }, '2026')).toBe(false);
    expect(isProjectDirty(initial, { ...initial, academicYear: '2026' }, '2026')).toBe(false);
    expect(isProjectDirty(initial, { ...initial, academicYear: '2025' }, '2026')).toBe(true);
    expect(isProjectDirty(initial, { ...initial, title: 'Mới' }, '2026')).toBe(true);
    expect(isProjectDirty(initial, { ...initial, members: [{ ...studentA, isLeader: true }] }, '2026')).toBe(true);

    const valid = {
      academicYear: '2026',
      title: '  Ứng dụng   học máy  ',
      dueOn: today,
      members: [
        { ...studentA, isLeader: true },
        { ...studentB, isLeader: false },
      ],
    };
    expect(firstOf(checkProject(valid, today))).toBe('');
    expect(firstOf(checkProject({ ...valid, academicYear: '' }, today))).toBe('Hãy chọn năm học.');
    expect(firstOf(checkProject({ ...valid, title: 'a' }, today))).toContain('Tên đề tài');
    expect(firstOf(checkProject({ ...valid, dueOn: '2026-12-25' }, today))).toBe('Hạn nghiệm thu phải từ hôm nay trở đi.');
    expect(firstOf(checkProject({ ...valid, members: [] }, today))).toContain('ít nhất một sinh viên');
    expect(firstOf(checkProject({
      ...valid,
      members: [{ ...studentA, isLeader: true }, { ...studentA, isLeader: false }],
    }, today))).toBe('Mỗi sinh viên chỉ có một lần trong nhóm.');
    expect(firstOf(checkProject({
      ...valid,
      members: [{ ...studentA, isLeader: false }, { ...studentB, isLeader: false }],
    }, today))).toBe('Nhóm cần đúng một trưởng nhóm.');

    expect(projectCreateBody(valid)).toEqual({
      academicYear: 2026,
      title: 'Ứng dụng học máy',
      dueOn: today,
      members: [
        { studentId: studentA.id, isLeader: true },
        { studentId: studentB.id, isLeader: false },
      ],
    });
    expect(projectEditBody(valid, 'v2')).toEqual({
      academicYear: 2026,
      title: 'Ứng dụng học máy',
      dueOn: today,
      members: [
        { studentId: studentA.id, isLeader: true },
        { studentId: studentB.id, isLeader: false },
      ],
      version: 'v2',
    });
    expect(projectDraftOf({
      academicYear: 2026,
      title: 'Đề tài A',
      dueOn: '2027-03-01',
      members: [{ ...studentA, className: '22IT1', isLeader: true }],
    })).toEqual({
      academicYear: '2026',
      title: 'Đề tài A',
      dueOn: '2027-03-01',
      members: [{ ...studentA, isLeader: true }],
    });
  });

  test('validates and builds report and result FormData payloads', () => {
    const report = projectReportBody(pdf, 'v3');
    expect(report.get('file')).toBe(pdf);
    expect(report.get('version')).toBe('v3');

    expect(checkProjectResult('', pdf)).toEqual({ result: 'Hãy chọn kết quả nghiệm thu.' });
    expect(checkProjectResult('PASSED', null)).toEqual({ file: 'Hãy chọn một tệp PDF.' });
    expect(checkProjectResult('FAILED', new File(['x'], 'note.docx'))).toEqual({ file: 'Tệp phải là PDF.' });
    expect(checkPdfField(null)).toEqual({ file: 'Hãy chọn một tệp PDF.' });
    expect(checkPdfField(pdf)).toEqual({});
    expect(checkProjectResult('', null)).toEqual({
      result: 'Hãy chọn kết quả nghiệm thu.',
      file: 'Hãy chọn một tệp PDF.',
    });
    expect(checkProjectResult('PASSED', pdf)).toEqual({});

    const result = projectResultBody('PASSED', pdf, 'v4');
    expect(result.get('result')).toBe('PASSED');
    expect(result.get('file')).toBe(pdf);
    expect(result.get('version')).toBe('v4');
  });

  test('a correction needs a change and a reason, and the minutes are optional', () => {
    const minutes = new File(['%PDF-'], 'bien-ban.pdf', { type: 'application/pdf' });
    const draft = { result: 'FAILED', reason: ' Ghi nhầm ', file: null } as const;
    expect(checkCorrection({ ...draft, result: 'PASSED' }, 'PASSED')).toEqual({ change: 'Hãy đổi kết quả hoặc chọn biên bản mới.' });
    expect(checkCorrection({ ...draft, reason: ' a ' }, 'PASSED')).toEqual({ reason: 'Hãy nhập lý do sửa kết quả.' });
    expect(checkCorrection({ ...draft, result: 'PASSED', file: minutes }, 'PASSED')).toEqual({});
    expect(checkCorrection({ result: 'PASSED', reason: ' a ', file: new File(['x'], 'bad.txt') }, 'PASSED')).toEqual({
      reason: 'Hãy nhập lý do sửa kết quả.',
      file: 'Tệp phải là PDF.',
    });
    expect(checkCorrection({ result: 'PASSED', reason: ' a ', file: null }, 'PASSED')).toEqual({
      change: 'Hãy đổi kết quả hoặc chọn biên bản mới.',
      reason: 'Hãy nhập lý do sửa kết quả.',
    });
    expect(checkCorrection(draft, 'PASSED')).toEqual({});
    const body = correctionBody(draft, 'v5');
    expect([body.get('result'), body.get('reason'), body.get('version'), body.has('file')]).toEqual(['FAILED', 'Ghi nhầm', 'v5', false]);
    expect(correctionBody({ ...draft, file: minutes }, 'v5').get('file')).toBeInstanceOf(File);
  });
});

describe('conference form and proceedings', () => {
  const today = '2026-12-26';

  test('validates conference drafts, dirty checks and FormData payloads', () => {
    const initial = emptyConferenceDraft();
    expect(isConferenceDirty(initial, { ...initial }, null)).toBe(false);
    expect(isConferenceDirty(initial, { ...initial, name: 'HT' }, null)).toBe(true);
    expect(isConferenceDirty(initial, initial, pdf)).toBe(true);

    const draft = { name: '  Hội thảo   CNTT  ', heldOn: today, place: '  Hội trường   Khu A  ' };
    expect(firstOf(checkConference(draft, today, null, 'create'))).toBe('Hãy chọn một tệp PDF.');
    expect(firstOf(checkConference(draft, today, pdf, 'create'))).toBe('');
    expect(firstOf(checkConference(draft, today, null, 'edit'))).toBe('');
    expect(firstOf(checkConference(draft, today, new File(['x'], 'plan.txt'), 'edit'))).toBe('Tệp phải là PDF.');
    expect(firstOf(checkConference({ ...draft, name: 'a' }, today, pdf, 'create'))).toContain('Tên hội thảo');
    expect(firstOf(checkConference({ ...draft, heldOn: '2026-12-25' }, today, pdf, 'create'))).toBe('Ngày tổ chức phải từ hôm nay trở đi.');
    expect(firstOf(checkConference({ ...draft, place: 'x' }, today, pdf, 'create'))).toContain('Địa điểm');

    const created = conferenceFormBody(draft, { mode: 'create', file: pdf });
    expect(created.get('name')).toBe('Hội thảo CNTT');
    expect(created.get('heldOn')).toBe(today);
    expect(created.get('place')).toBe('Hội trường Khu A');
    expect(created.get('file')).toBe(pdf);
    expect(created.get('version')).toBeNull();

    const edited = conferenceFormBody(draft, { mode: 'edit', file: null, version: 'v5' });
    expect(edited.get('name')).toBe('Hội thảo CNTT');
    expect(edited.get('version')).toBe('v5');
    expect(edited.get('file')).toBeNull();

    expect(conferenceDraftOf({ name: 'Hội thảo A', heldOn: '2027-02-01', place: 'Phòng B101' }))
      .toEqual({ name: 'Hội thảo A', heldOn: '2027-02-01', place: 'Phòng B101' });

    const proceedings = proceedingsFormBody(pdf, 'v6');
    expect(proceedings.get('file')).toBe(pdf);
    expect(proceedings.get('version')).toBe('v6');
  });
});
