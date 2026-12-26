import { describe, expect, test } from 'vitest';
import type { Role } from '../../shared/roles';
import { canSeeHistory } from './history-access';
import { readHistoryAddress } from './history-address';
import { diffValues } from './history-diff';
import { describeActor, describeDeed, describeRecord } from './history-sentence';
import { emptyHistoryQuery, hasActiveHistoryFilters, historyPath, isInvalidDateRange } from './history-query';
import { actionLabels, describeField, describeHiddenValues, describeKind, describeStatus, hiddenAdvisingNotice, hiddenValuesNotice, missingFileText, missingRecordText, recordTypeLabels, sourceOptions } from './history-words';

const userId = '11111111-1111-4111-8111-111111111111';
const courseId = '22222222-2222-4222-8222-222222222222';
const unknownId = '33333333-3333-4333-8333-333333333333';
const fileId = '44444444-4444-4444-8444-444444444444';

describe('access, address and query', () => {
  test('only Admin can see history', () => {
    const roles: Role[] = ['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary', 'Lecturer'];
    expect(roles.filter(canSeeHistory)).toEqual(['Admin']);
  });

  test('recognizes /history and defaults source filter to person', () => {
    expect(readHistoryAddress('/history')).toEqual({ area: 'history' });
    expect(readHistoryAddress('/history/')).toEqual({ area: 'history' });
    expect(readHistoryAddress('/administration')).toBeNull();
    expect(emptyHistoryQuery.source).toBe('person');
    expect(sourceOptions[0]).toEqual({ value: 'person', label: 'Người dùng' });
  });

  test('builds query path and validates date range', () => {
    expect(historyPath(emptyHistoryQuery)).toBe('/audit-logs?source=person&page=1&pageSize=20');
    expect(historyPath({ ...emptyHistoryQuery, source: '', recordType: 'theses', from: '2026-01-01', to: '2026-12-31' }))
      .toBe('/audit-logs?recordType=theses&from=2026-01-01&to=2026-12-31&page=1&pageSize=20');
    expect(isInvalidDateRange({ from: '2026-12-31', to: '2026-01-01' })).toBe(true);
    expect(historyPath({ ...emptyHistoryQuery, from: '2026-12-31', to: '2026-01-01' })).toBeNull();
    expect(hasActiveHistoryFilters(emptyHistoryQuery)).toBe(false);
    expect(hasActiveHistoryFilters({ ...emptyHistoryQuery, source: 'system' })).toBe(true);
  });
});

describe('words', () => {
  test('covers all 32 record types and core backend actions', () => {
    expect(Object.keys(recordTypeLabels)).toHaveLength(33);
    const actions = [
      'user.first_sign_in', 'user.blocked', 'user.unblocked', 'user.department_changed', 'user.received',
      'assignment.granted', 'assignment.revoked', 'faculty.received', 'department.received',
      'semester.received', 'course.received', 'student.received', 'major.received',
      'program.received', 'program.courses_received', 'program.outcomes_received',
      'lecturer.research_changed', 'lecturer.titles_received',
      'qualification.created', 'qualification.updated', 'qualification.deleted',
      'faculty_rules.saved', 'faculty_rules.approved', 'workload.quota_received', 'workload.closed',
      'teaching_plan.opened', 'teaching_plan.submitted', 'teaching_plan.approved', 'teaching_plan.rejected', 'teaching_plan.reopened',
      'course_section.received', 'course_section.removed', 'course_section.assigned', 'course_section.reassigned',
      'thesis.registered', 'thesis.changed', 'thesis.reviewer_chosen', 'thesis.deadlines_set',
      'thesis.outline_approved', 'thesis.draft_submitted', 'thesis.plagiarism_checked',
      'thesis.scored', 'thesis.graded', 'thesis.failed', 'thesis.fail_undone', 'thesis.cancelled',
      'thesis_council.created', 'thesis_council.changed', 'thesis_council.submitted',
      'thesis_council.approved', 'thesis_council.rejected', 'thesis_council.reopened',
      'research.declared', 'research.edited', 'research.author_joined', 'research.author_left',
      'research.verified', 'research.approved', 'research.returned',
      'student_project.created', 'student_project.edited', 'student_project.endorsed', 'student_project.approved', 'student_project.returned', 'student_project.submitted', 'student_project.finished', 'student_project.corrected',
      'conference.created', 'conference.edited', 'conference.endorsed', 'conference.approved', 'conference.returned', 'conference.proceedings_added',
      'syllabus.created', 'syllabus.edited', 'syllabus.submitted', 'syllabus.approved', 'syllabus.returned',
      'request.created', 'request.edited', 'request.submitted', 'request.approved', 'request.rejected', 'request.withdrawn',
      'request.cancel_requested', 'request.cancelled', 'request.cancel_refused',
      'delegation.created', 'delegation.ended', 'delegation.expired',
      'lab_room.created', 'lab_room.edited', 'lab_room.deleted',
      'lab_equipment.created', 'lab_equipment.edited', 'lab_equipment.deleted',
      'lab_booking.created', 'lab_booking.edited', 'lab_booking.approved', 'lab_booking.rejected', 'lab_booking.cancelled',
      'equipment_report.created', 'equipment_report.started', 'equipment_report.finished',
      'student_class.received', 'student.class_received', 'student.status_received', 'class_adviser.received', 'class_adviser.removed',
      'course_results.received', 'student_semesters.received', 'scholarships.received', 'advising_entry.created', 'advising_entry.edited',
      'report.exported',
      'user.signed_in', 'user.signed_out', 'user.sign_in_refused', 'file.downloaded',
    ];
    for (const action of actions) {
      expect(actionLabels[action]).toBeTruthy();
    }
    expect(describeStatus('APPROVED', 'research_outputs')).toBe('Đã duyệt');
    expect(describeStatus('HEAD_REVIEW', 'syllabuses')).toBe('Chờ Trưởng Bộ môn');
    expect(describeStatus('WITHDRAWN', 'requests')).toBe('Đã rút');
    expect(describeKind('CLASS_CHANGE', 'requests')).toBe('Đổi lịch giảng');
    expect(describeField('title', 'requests')).toBe('Tiêu đề');
    expect(describeStatus('CANCELLED', 'lab_bookings')).toBe('Đã hủy');
    expect(describeStatus('IN_PROGRESS', 'equipment_reports')).toBe('Đang xử lý');
    expect(describeStatus('ENDORSING', 'student_projects')).toBe('Chờ Phó Trưởng khoa');
    expect(describeStatus('APPROVING', 'conferences')).toBe('Chờ Trưởng khoa');
    expect(describeStatus('SUBMITTED', 'student_projects')).toBe('Chờ nghiệm thu');
    expect(describeStatus('PASSED', 'student_projects')).toBe('Đạt');
    expect(describeStatus('FAILED', 'student_projects')).toBe('Không đạt');
    expect(describeField('title', 'student_projects')).toBe('Tên đề tài');
    expect(describeField('name', 'conferences')).toBe('Tên hội thảo');
    expect(describeField('members', 'student_projects')).toBe('Nhóm sinh viên');
    expect(hiddenValuesNotice).toBe('Định mức và giờ chỉ Trưởng khoa và người đó được xem.');
    expect(describeHiddenValues('lecturer_workloads')).toBe(hiddenValuesNotice);
    expect(describeHiddenValues('advising_entries')).toBe(hiddenAdvisingNotice);
  });
});

describe('diffValues', () => {
  test('omits equal fields and treats null and undefined as equal', () => {
    const diffs = diffValues(
      { status: 'DRAFT', note: null, extra: 'same' },
      { status: 'DEPT_PROPOSED', extra: 'same' },
      {},
      'teaching_plans',
    );
    expect(diffs).toEqual([{
      key: 'status',
      label: 'Trạng thái',
      before: ['Bản nháp'],
      after: ['Chờ duyệt'],
    }]);
  });

  test('resolves ids, missing names, fileId and unknown field keys', () => {
    const diffs = diffValues(
      { lecturerId: userId, reviewerId: unknownId, fileId: null, customField: 'old' },
      { lecturerId: userId, reviewerId: userId, fileId, customField: 'new' },
      { [userId]: 'Nguyễn Văn A', [fileId]: 'quyet-dinh.pdf (PDF, 12 KB)' },
      'theses',
    );
    expect(diffs).toEqual([
      { key: 'reviewerId', label: 'Giảng viên phản biện', before: [missingRecordText], after: ['Nguyễn Văn A'] },
      { key: 'fileId', label: 'Tệp đính kèm', before: ['—'], after: ['quyet-dinh.pdf (PDF, 12 KB)'] },
      { key: 'customField', label: 'Thông tin khác', before: ['old'], after: ['new'] },
    ]);
  });

  test('flattens nested content and formats list values without raw JSON', () => {
    const diffs = diffValues(
      null,
      {
        rules: [{ code: 'K_SIZE', min: 0, max: 60, value: 1 }],
        outcomes: [{ code: 'CLO1', content: 'Hiểu cơ bản', links: [courseId] }],
        sessions: [{ weekday: 1, firstPeriod: 1, lastPeriod: 3, room: 'A101' }],
        authors: [{ id: userId, role: 'FIRST_CORR' }],
        members: [{ lecturerId: userId, role: 'CHAIR' }],
        deadlines: ['2026-09-01'],
        content: { title: 'Bài báo', category: 'SCOPUS' },
      },
      { [userId]: 'Trần Thị B', [courseId]: 'PLO2' },
      'research_outputs',
    );
    const allLines = diffs.flatMap(entry => entry.after);
    for (const line of allLines) {
      expect(line).not.toContain('{');
      expect(line).not.toContain('[object Object]');
    }
    expect(diffs.find(d => d.key === 'rules')?.after).toEqual(['Hệ số sĩ số lớp (0–60): 1']);
    expect(diffs.find(d => d.key === 'outcomes')?.after).toEqual(['CLO1: Hiểu cơ bản (PLO2)']);
    expect(diffs.find(d => d.key === 'sessions')?.after).toEqual(['Thứ 2, tiết 1–3, phòng A101']);
    expect(diffs.find(d => d.key === 'authors')?.after).toEqual(['Trần Thị B (Tác giả chính hoặc liên hệ)']);
    expect(diffs.find(d => d.key === 'members')?.after).toEqual(['Trần Thị B (Chủ tịch)']);
    expect(diffs.find(d => d.key === 'deadlines')?.after).toEqual(['Đề cương: 01/09/2026']);
    expect(diffs.find(d => d.key === 'category')?.after).toEqual(['Bài báo Scopus']);
  });

  test('handles top-level arrays for program courses and outcomes', () => {
    const courseDiffs = diffValues(
      [],
      [{ courseId, knowledgeBlock: 'Cơ sở ngành', plannedSemester: 3 }],
      { [courseId]: 'Cấu trúc dữ liệu' },
      'programs',
    );
    expect(courseDiffs).toEqual([{
      key: 'courses',
      label: 'Danh sách học phần',
      before: ['Không có'],
      after: ['Cấu trúc dữ liệu · Cơ sở ngành · Học kỳ 3'],
    }]);
  });

  test('formats E-Office request and delegation audit values', () => {
    const diffs = diffValues(
      { status: 'PENDING' },
      { kind: 'PURCHASE', amount: 1500000, status: 'APPROVED', result: 'APPROVED', byDelegation: true },
      {},
      'requests',
    );
    expect(diffs.find(d => d.key === 'kind')?.after).toEqual(['Mua sắm vật tư']);
    expect(diffs.find(d => d.key === 'amount')?.after).toEqual(['1.500.000 đồng']);
    expect(diffs.find(d => d.key === 'status')?.after).toEqual(['Đã duyệt']);
    expect(diffs.find(d => d.key === 'result')?.after).toEqual(['Đã duyệt']);
    expect(diffs.find(d => d.key === 'byDelegation')?.after).toEqual(['Có']);
  });

  test('formats lab audit values and deleted record sentences', () => {
    const diffs = diffValues(
      { inUse: true, condition: 'WORKING', status: 'NEW' },
      { inUse: false, condition: 'BROKEN', status: 'IN_PROGRESS' },
      {},
      'equipment_reports',
    );
    expect(diffs.find(d => d.key === 'inUse')?.before).toEqual(['Đang dùng']);
    expect(diffs.find(d => d.key === 'inUse')?.after).toEqual(['Ngừng dùng']);
    expect(diffs.find(d => d.key === 'condition')?.before).toEqual(['Dùng tốt']);
    expect(diffs.find(d => d.key === 'condition')?.after).toEqual(['Đang hỏng']);
    expect(diffs.find(d => d.key === 'status')?.after).toEqual(['Đang xử lý']);

    expect(describeRecord({
      recordType: 'lab_rooms',
      recordName: null,
      action: 'lab_room.deleted',
      oldValue: { name: 'Lab AI', code: 'A101' },
      newValue: null,
      names: {},
    })).toBe('Lab AI (A101)');
    expect(describeRecord({
      recordType: 'lab_equipment',
      recordName: null,
      action: 'lab_equipment.deleted',
      oldValue: { name: 'Máy chiếu', code: 'MC-01' },
      newValue: null,
      names: {},
    })).toBe('Máy chiếu (MC-01)');
  });

  test('formats what the offices sent about classes without technical keys or raw ids', () => {
    const diffs = diffValues(
      null,
      { cohort: 2023, lecturerId: userId, classId: courseId, added: 10, changed: 2 },
      { [userId]: 'Trần Thị B', [courseId]: 'Lớp 22IT1' },
      'student_classes',
    );
    expect(Object.fromEntries(diffs.map(({ key, after }) => [key, after]))).toEqual({
      cohort: ['2023'], lecturerId: ['Trần Thị B'], classId: ['Lớp 22IT1'], added: ['10'], changed: ['2'],
    });
  });

  test('formats student status changes and scholarship list counts without raw ids or keys', () => {
    const statusDiffs = diffValues(
      { studyStatus: 'STUDYING', statusDecidedOn: null, statusSemesterId: null },
      { studyStatus: 'EXPELLED', statusDecidedOn: '2026-06-26', statusSemesterId: courseId },
      { [courseId]: 'Học kỳ 2, 2025–2026' },
      'students',
    );
    expect(statusDiffs).toEqual([
      { key: 'studyStatus', label: 'Tình trạng học tập', before: ['Đang học'], after: ['Bị buộc thôi học'] },
      { key: 'statusDecidedOn', label: 'Ngày quyết định', before: ['—'], after: ['26/06/2026'] },
      { key: 'statusSemesterId', label: 'Học kỳ quyết định', before: ['—'], after: ['Học kỳ 2, 2025–2026'] },
    ]);

    const graduatedDiffs = diffValues(
      { studyStatus: 'STUDYING' },
      { studyStatus: 'GRADUATED' },
      {},
      'students',
    );
    expect(graduatedDiffs).toEqual([
      { key: 'studyStatus', label: 'Tình trạng học tập', before: ['Đang học'], after: ['Đã tốt nghiệp'] },
    ]);

    const scholarshipDiffs = diffValues(
      null,
      { added: 18, changed: 2, removed: 1 },
      {},
      'semesters',
    );
    expect(scholarshipDiffs).toEqual([
      { key: 'added', label: 'Số bản ghi thêm mới', before: ['—'], after: ['18'] },
      { key: 'changed', label: 'Số bản ghi cập nhật', before: ['—'], after: ['2'] },
      { key: 'removed', label: 'Số bản ghi gỡ bỏ', before: ['—'], after: ['1'] },
    ]);
  });

  test('shows the values of a student project and a conference in words', () => {
    const project = diffValues(
      { state: 'SUBMITTED', fileId: null, members: ['Sinh viên mẫu 01 (MAU-SV01)'] },
      { state: 'PASSED', fileId, members: ['Sinh viên mẫu 01 (MAU-SV01)', 'Sinh viên mẫu 02 (MAU-SV02)'] },
      { [fileId]: 'bien-ban.pdf' },
      'student_projects',
    );
    expect(project).toEqual([
      { key: 'state', label: 'Trạng thái', before: ['Chờ nghiệm thu'], after: ['Đạt'] },
      { key: 'fileId', label: 'Biên bản nghiệm thu', before: ['—'], after: ['bien-ban.pdf'] },
      { key: 'members', label: 'Nhóm sinh viên', before: ['Sinh viên mẫu 01 (MAU-SV01)'], after: ['Sinh viên mẫu 01 (MAU-SV01)', 'Sinh viên mẫu 02 (MAU-SV02)'] },
    ]);

    const conference = diffValues({ state: 'ENDORSING', heldOn: '2027-05-10' }, { state: 'APPROVING', heldOn: '2027-05-11' }, {}, 'conferences');
    expect(conference).toEqual([
      { key: 'state', label: 'Trạng thái', before: ['Chờ Phó Trưởng khoa'], after: ['Chờ Trưởng khoa'] },
      { key: 'heldOn', label: 'Ngày tổ chức', before: ['10/05/2027'], after: ['11/05/2027'] },
    ]);
  });
});

describe('what people read', () => {
  const technical = /[0-9a-f]{8}-[0-9a-f]{4}|[0-9a-f]{32,}|\b[a-z]+_[a-z]+\b|\b[a-z]+[A-Z][a-z]+\b|[{}]/;
  const entry = { recordType: 'requests', recordName: null, oldValue: null, newValue: null, names: {} };

  test('never shows an id, a hash or a field key, also in old entries', () => {
    const diffs = diffValues(null, {
      fileId, reviewerId: unknownId, checksum: 'a'.repeat(64), semesterCode: '20261',
      classChange: { semesterId: courseId, semesterCode: '20261', classCode: 'IT101-1', newDate: '2026-08-19', newRoom: 'A101' },
    }, { [courseId]: 'Học kỳ 1, 2026–2027' }, 'requests');
    for (const diff of diffs) {
      expect(diff.label).not.toMatch(technical);
      for (const line of diff.after) expect(line).not.toMatch(technical);
    }
    expect(diffs.find(diff => diff.key === 'fileId')?.after).toEqual([missingFileText]);
    expect(diffs.find(diff => diff.key === 'semesterId')?.after).toEqual(['Học kỳ 1, 2026–2027']);
    expect(diffs.some(diff => diff.key === 'semesterCode')).toBe(false);
  });

  test('tells every action as a sentence', () => {
    for (const action of Object.keys(actionLabels)) expect(describeDeed(action)).toMatch(/^đã \p{Ll}/u);
    expect(describeDeed('request.approved')).toBe('đã duyệt đơn từ');
    expect(describeDeed('something.new')).toBe('đã thao tác khác');
  });

  test('names a record that is gone by what its history says', () => {
    expect(describeRecord({ ...entry, action: 'request.approved', recordName: 'Nghỉ phép (DT-000001)' })).toBe('Nghỉ phép (DT-000001)');
    expect(describeRecord({ ...entry, action: 'assignment.revoked', recordType: 'assignments', oldValue: { userId, role: 'Dean' }, names: { [userId]: 'Trần Thị B' } }))
      .toBe('Trần Thị B');
    expect(describeRecord({ ...entry, action: 'qualification.deleted', recordType: 'lecturer_qualifications', oldValue: { title: 'IELTS 7.0' } })).toBe('IELTS 7.0');
    expect(describeRecord({ ...entry, action: 'course.received', recordType: 'courses', newValue: { name: 'Lập trình', code: 'IT101' } })).toBe('Lập trình (IT101)');
    expect(describeRecord({ ...entry, action: 'course_section.removed', recordType: 'course_sections', oldValue: { courseId, classCode: 'IT101-1' }, names: { [courseId]: 'Lập trình (IT101)' } }))
      .toBe('Lập trình (IT101) (IT101-1)');
    expect(describeRecord({ ...entry, action: 'request.edited' })).toBe('Dữ liệu đã xóa (đơn từ)');
    expect(describeRecord({ ...entry, action: 'report.exported', recordType: 'report_exports', recordName: 'Trần Thị B', newValue: { report: 'Khóa luận' } })).toBe('Khóa luận');
  });

  test('tells sign-ins, downloads and what the calendar ended', () => {
    const person = { id: userId, name: 'Trần Thị B', email: null };
    expect(describeActor({ action: 'request.approved', person, newValue: null })).toBe('Trần Thị B');
    expect(describeActor({ action: 'user.sign_in_refused', person: null, newValue: { email: 'la@example.com', refusal: 'NOT_SCHOOL_ACCOUNT' } })).toBe('la@example.com');
    expect(describeActor({ action: 'user.sign_in_refused', person: null, newValue: { email: null } })).toBe('Người chưa xác định');
    expect(describeActor({ action: 'delegation.expired', person: null, newValue: null })).toBe('Hệ thống');
    expect(describeActor({ action: 'course.received', person: null, newValue: null })).toBe('Phòng ban của Trường');
    expect(describeRecord({ ...entry, action: 'school_data.received', recordType: 'school_data', recordName: 'Dữ liệu của các phòng' })).toBe('');
    expect(describeRecord({ ...entry, action: 'user.signed_in', recordType: 'sign_ins', recordName: 'Trần Thị B' })).toBe('');
    expect(describeRecord({ ...entry, action: 'user.sign_in_refused', recordType: 'sign_ins', newValue: { refusal: 'BLOCKED' } })).toBe('Tài khoản đã bị khóa');
    const download = { ...entry, action: 'file.downloaded', recordType: 'files', newValue: { recordType: 'requests', recordId: courseId }, names: { [courseId]: 'Nghỉ phép (DT-000001)' } };
    expect(describeRecord({ ...download, recordName: 'don.pdf (PDF, 1 KB)' })).toBe('don.pdf (PDF, 1 KB) của Nghỉ phép (DT-000001)');
    expect(describeRecord(download)).toBe('Tệp của Nghỉ phép (DT-000001)');
    expect(diffValues(null, download.newValue, download.names, 'files').map(diff => [diff.label, ...diff.after]))
      .toEqual([['Loại dữ liệu', 'Đơn từ'], ['Tệp của', 'Nghỉ phép (DT-000001)']]);
  });
});
