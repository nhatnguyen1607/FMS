import { describe, expect, test } from 'vitest';
import type { Role } from '../../shared/roles';
import { canSeeHistory } from './history-access';
import { readHistoryAddress } from './history-address';
import { diffValues } from './history-diff';
import { emptyHistoryQuery, hasActiveHistoryFilters, historyPath, isInvalidDateRange } from './history-query';
import { actionLabels, describeField, describeKind, describeStatus, hiddenValuesNotice, missingRecordText, newFileText, recordTypeLabels, sourceOptions } from './history-words';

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
  test('covers all 21 record types and core backend actions', () => {
    expect(Object.keys(recordTypeLabels)).toHaveLength(21);
    const actions = [
      'user.first_sign_in', 'user.blocked', 'user.unblocked', 'user.department_changed', 'user.received',
      'assignment.granted', 'assignment.revoked', 'faculty.received', 'department.received',
      'semester.received', 'course.received', 'student.received', 'major.received',
      'program.received', 'program.courses_received', 'program.outcomes_received',
      'lecturer.research_changed', 'lecturer.titles_received',
      'qualification.created', 'qualification.updated', 'qualification.deleted',
      'faculty_rules.saved', 'faculty_rules.approved', 'workload.quota_received', 'workload.closed',
      'teaching_plan.opened', 'teaching_plan.submitted', 'teaching_plan.approved', 'teaching_plan.rejected', 'teaching_plan.reopened',
      'course_section.received', 'course_section.removed', 'course_section.assigned',
      'thesis.registered', 'thesis.changed', 'thesis.reviewer_chosen', 'thesis.deadlines_set',
      'thesis.outline_approved', 'thesis.draft_submitted', 'thesis.plagiarism_checked',
      'thesis.scored', 'thesis.graded', 'thesis.failed',
      'thesis_council.created', 'thesis_council.changed', 'thesis_council.submitted',
      'thesis_council.approved', 'thesis_council.rejected', 'thesis_council.reopened',
      'research.declared', 'research.edited', 'research.author_joined', 'research.author_left',
      'research.verified', 'research.approved', 'research.returned',
      'syllabus.created', 'syllabus.edited', 'syllabus.submitted', 'syllabus.approved', 'syllabus.returned',
      'request.created', 'request.edited', 'request.submitted', 'request.approved', 'request.rejected', 'request.withdrawn',
      'delegation.created', 'delegation.ended',
    ];
    for (const action of actions) {
      expect(actionLabels[action]).toBeTruthy();
    }
    expect(describeStatus('APPROVED', 'research_outputs')).toBe('Đã duyệt');
    expect(describeStatus('HEAD_REVIEW', 'syllabuses')).toBe('Chờ Trưởng Bộ môn');
    expect(describeStatus('WITHDRAWN', 'requests')).toBe('Đã rút');
    expect(describeKind('CLASS_CHANGE', 'requests')).toBe('Đổi lịch giảng');
    expect(describeField('title', 'requests')).toBe('Tiêu đề');
    expect(hiddenValuesNotice).toBe('Định mức và giờ chỉ Trưởng khoa và người đó được xem.');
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
      { [userId]: 'Nguyễn Văn A' },
      'theses',
    );
    expect(diffs).toEqual([
      { key: 'reviewerId', label: 'Giảng viên phản biện', before: [missingRecordText], after: ['Nguyễn Văn A'] },
      { key: 'fileId', label: 'Tệp đính kèm', before: ['—'], after: [newFileText] },
      { key: 'customField', label: 'customField', before: ['old'], after: ['new'] },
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
});
