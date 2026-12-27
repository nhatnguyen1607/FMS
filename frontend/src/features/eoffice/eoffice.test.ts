import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { formatMoney } from '../../shared/format-number';
import { roleLabels } from '../../shared/roles';
import { weekdayOf } from '../../shared/timetable';
import { checkDelegation, emptyDelegationDraft } from './delegation-form';
import {
  canCreateReferral,
  canDecideRequests,
  canManageDelegations,
  canSeeOwnRequests,
  canSeeRequests,
  isDeanOfFaculty,
  ownRequestKindsFor,
  skipsDepartmentStep,
} from './eoffice-access';
import { eofficeAddress, readEOfficeAddress } from './eoffice-address';
import type { RequestDetail } from './eoffice-api';
import { emptyRequestsQuery, requestsPath, toggleRequestGroup } from './eoffice-query';
import {
  approverRolesFor,
  datesForSession,
  emptyRequestDraft,
  checkRequest,
  formatAmountDigits,
  readAmountDigits,
  requestDraftOf,
  requestFormBody,
} from './request-form';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';

const sampleId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const facultyId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e10';
const departmentId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e20';
const otherDeptId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e21';
const student = { id: '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e30', code: '22IT001', name: 'Nguyễn Văn A' };
const pdf = new File(['%PDF-'], 'minh-chung.pdf');

describe('access and addresses', () => {
  test('checks E-Office permissions by role and portfolio', () => {
    expect(canSeeRequests({ role: 'Admin', portfolio: null })).toBe(false);
    expect(canSeeRequests({ role: 'Dean', portfolio: null })).toBe(true);
    expect(canSeeRequests({ role: 'ViceDean', portfolio: 'facilities' })).toBe(true);
    expect(canSeeRequests({ role: 'DepartmentHead', portfolio: null })).toBe(true);
    expect(canSeeRequests({ role: 'Secretary', portfolio: null })).toBe(true);
    expect(canSeeRequests({ role: 'Lecturer', portfolio: null })).toBe(false);

    expect(canSeeOwnRequests({ role: 'Lecturer', portfolio: null })).toBe(true);
    expect(canSeeOwnRequests({ role: 'DepartmentHead', portfolio: null })).toBe(true);
    expect(canSeeOwnRequests({ role: 'Dean', portfolio: null })).toBe(false);
    expect(canSeeOwnRequests({ role: 'Admin', portfolio: null })).toBe(false);
    expect(canSeeOwnRequests({ role: 'Secretary', portfolio: null })).toBe(true);
    expect(canSeeOwnRequests({ role: 'ViceDean', portfolio: 'training' })).toBe(true);
    expect(ownRequestKindsFor({ role: 'Secretary' })).not.toContain('CLASS_CHANGE');
    expect(ownRequestKindsFor({ role: 'ViceDean' })).toContain('CLASS_CHANGE');

    expect(canManageDelegations({ role: 'Dean', portfolio: null })).toBe(true);
    expect(canManageDelegations({ role: 'Dean', portfolio: null, actingUntil: '2026-12-31' })).toBe(false);
    expect(canManageDelegations({ role: 'Admin', portfolio: null })).toBe(false);
    expect(canCreateReferral({ role: 'Secretary', portfolio: null })).toBe(true);
    expect(canCreateReferral({ role: 'Dean', portfolio: null })).toBe(false);
    expect(canDecideRequests({ role: 'ViceDean', portfolio: 'facilities' })).toBe(true);
    expect(canDecideRequests({ role: 'Secretary', portfolio: null })).toBe(false);
  });

  test('a Dean creates no request under another role of the same faculty', () => {
    expect(isDeanOfFaculty({ facultyId }, [{ role: 'Lecturer', facultyId }, { role: 'Dean', facultyId }])).toBe(true);
    expect(isDeanOfFaculty({ facultyId }, [{ role: 'Lecturer', facultyId }, { role: 'Dean', facultyId: otherDeptId }])).toBe(false);
    expect(isDeanOfFaculty({ facultyId }, [{ role: 'ViceDean', facultyId }, { role: 'Dean', facultyId, actingUntil: '2026-12-31' }])).toBe(false);
  });

  test('a department head, a Vice Dean and a Secretary send their own requests straight to the Dean', () => {
    expect(skipsDepartmentStep(
      { role: 'DepartmentHead', facultyId, departmentId },
      [{ role: 'DepartmentHead', facultyId, departmentId }],
    )).toBe(true);
    expect(skipsDepartmentStep(
      { role: 'Lecturer', facultyId, departmentId: null },
      [{ role: 'DepartmentHead', facultyId, departmentId }],
    )).toBe(true);
    expect(skipsDepartmentStep(
      { role: 'Lecturer', facultyId, departmentId: otherDeptId },
      [{ role: 'DepartmentHead', facultyId, departmentId }],
    )).toBe(false);
    expect(skipsDepartmentStep({ role: 'ViceDean', facultyId, departmentId: null }, [])).toBe(true);
    expect(skipsDepartmentStep({ role: 'Secretary', facultyId, departmentId: null }, [])).toBe(true);
  });

  test('reads and builds E-Office addresses', () => {
    expect(readEOfficeAddress('/requests')).toEqual({ area: 'requests', id: null });
    expect(readEOfficeAddress('/requests/')).toEqual({ area: 'requests', id: null });
    expect(readEOfficeAddress(`/requests/${sampleId}`)).toEqual({ area: 'requests', id: sampleId });
    expect(readEOfficeAddress('/requests/not-a-uuid')).toEqual({ area: 'requests', id: null });
    expect(readEOfficeAddress('/my-requests')).toEqual({ area: 'my-requests' });
    expect(readEOfficeAddress('/delegations/')).toEqual({ area: 'delegations' });
    expect(readEOfficeAddress('/other')).toBeNull();

    expect(eofficeAddress({ area: 'requests', id: null })).toBe('/requests');
    expect(eofficeAddress({ area: 'requests', id: sampleId })).toBe(`/requests/${sampleId}`);
    expect(eofficeAddress({ area: 'my-requests' })).toBe('/my-requests');
    expect(eofficeAddress({ area: 'delegations' })).toBe('/delegations');
  });
});

describe('dates fitting a weekly session', () => {
  test('maps ISO dates to weekdays 1..7', () => {
    expect(weekdayOf('2026-12-21')).toBe(1);
    expect(weekdayOf('2026-12-26')).toBe(6);
    expect(weekdayOf('2026-12-27')).toBe(7);
  });

  test('returns matching dates inside the semester bounds', () => {
    expect(datesForSession('2026-12-21', '2027-01-10', 1)).toEqual([
      '2026-12-21',
      '2026-12-28',
      '2027-01-04',
    ]);
    expect(datesForSession('2026-12-21', '2026-12-27', 7)).toEqual(['2026-12-27']);
    expect(datesForSession('2026-12-28', '2026-12-21', 1)).toEqual([]);
  });
});

describe('amount formatting and parsing', () => {
  test('normalizes, formats and parses whole dong values', () => {
    expect(readAmountDigits('1.500.000 đ')).toBe('1500000');
    expect(readAmountDigits('000')).toBe('');
    expect(formatAmountDigits('')).toBe('');
    expect(formatAmountDigits('999999999999')).toBe('999.999.999.999');
    expect(formatMoney(1_500_000)).toBe('1.500.000 đồng');
  });
});

describe('request form rules and payloads', () => {
  test('returns approver roles in order', () => {
    expect(approverRolesFor('LEAVE', false)).toEqual(['DepartmentHead', 'Dean']);
    expect(approverRolesFor('LEAVE', true)).toEqual(['Dean']);
    expect(approverRolesFor('REFERRAL', false)).toEqual(['Dean']);
  });

  test('validates fields for each kind', () => {
    expect(firstOf(checkRequest(emptyRequestDraft(), null))).toContain('loại đơn');

    const leave = {
      ...emptyRequestDraft('LEAVE'),
      title: 'Xin nghỉ phép',
      content: 'Giải quyết việc gia đình',
      startsOn: '2026-12-28',
      endsOn: '2026-12-29',
    };
    expect(firstOf(checkRequest(leave, null))).toBe('');
    expect(Object.keys(checkRequest({ ...leave, title: ' ', endsOn: '' }, new File(['x'], 'note.docx')))).toEqual(['endsOn', 'title', 'file']);
    expect(firstOf(checkRequest({ ...leave, endsOn: '2026-12-27' }, null))).toContain('ngày bắt đầu');
    expect(firstOf(checkRequest(leave, new File(['x'], 'note.docx')))).toContain('PDF');

    const purchase = {
      ...emptyRequestDraft('PURCHASE'),
      title: 'Mua thiết bị',
      content: 'Cáp mạng phòng máy',
      amount: '1500000',
    };
    expect(firstOf(checkRequest(purchase, pdf))).toBe('');
    expect(firstOf(checkRequest({ ...purchase, amount: '' }, null))).toContain('Số tiền');
    expect(firstOf(checkRequest({ ...purchase, amount: '1000000000000' }, null))).toContain('Số tiền');

    const referral = {
      ...emptyRequestDraft('REFERRAL'),
      title: 'Giấy giới thiệu thực tập',
      content: 'Thực tập tại công ty ABC',
      student,
    };
    expect(firstOf(checkRequest(referral, null))).toBe('');
    expect(firstOf(checkRequest({ ...referral, student: null }, null))).toContain('sinh viên');
    expect(firstOf(checkRequest({ ...referral, startsOn: '2027-01-01' }, null))).toContain('cả hai');
    expect(firstOf(checkRequest({ ...referral, startsOn: '2027-01-01', endsOn: '2027-03-01' }, null))).toBe('');

    const session = { weekday: 1, firstPeriod: 1, lastPeriod: 3, room: 'A101' };
    const classChange = {
      ...emptyRequestDraft('CLASS_CHANGE'),
      title: 'Đổi lịch buổi 1',
      content: 'Trùng lịch họp Khoa',
      semesterId: sampleId,
      classCode: 'IT101',
      sessionKey: '1:1',
      oldDate: '2026-12-21',
      newDate: '2026-12-21',
      newFirstPeriod: '1',
      newLastPeriod: '3',
      newRoom: 'A101',
    };
    const context = { startsOn: '2026-12-01', endsOn: '2027-01-31', session };
    expect(firstOf(checkRequest(classChange, null, context))).toBe('Lịch mới phải khác lịch cũ.');
    expect(firstOf(checkRequest({ ...classChange, newRoom: 'a 101' }, null, context))).toBe('Lịch mới phải khác lịch cũ.');
    expect(firstOf(checkRequest({ ...classChange, newRoom: 'B202' }, null, context))).toBe('');
    expect(firstOf(checkRequest({ ...classChange, oldDate: '2026-12-22', newRoom: 'B202' }, null, context)))
      .toBe('Ngày học cũ không khớp với thời khóa biểu của lớp.');
    expect(firstOf(checkRequest({ ...classChange, newDate: '2027-02-01', newRoom: 'B202' }, null, context)))
      .toBe('Ngày học mới phải nằm trong học kỳ.');
  });

  test('builds FormData with only kind-specific fields and edit flags', () => {
    const draft = {
      ...emptyRequestDraft('PURCHASE'),
      title: '  Mua sắm  ',
      content: '  Bút lông bảng  ',
      startsOn: '2026-12-28',
      endsOn: '2026-12-29',
      amount: '250000',
      student,
    };
    const created = requestFormBody(draft, { mode: 'create', submit: true, file: pdf });
    expect(created.get('kind')).toBe('PURCHASE');
    expect(created.get('title')).toBe('Mua sắm');
    expect(created.get('amount')).toBe('250000');
    expect(created.get('submit')).toBe('true');
    expect(created.has('startsOn')).toBe(false);
    expect(created.has('studentId')).toBe(false);
    expect(created.has('file')).toBe(true);

    const edited = requestFormBody(draft, { mode: 'edit', file: null, removeFile: true, version: 'v2' });
    expect(edited.has('kind')).toBe(false);
    expect(edited.get('version')).toBe('v2');
    expect(edited.get('removeFile')).toBe('true');
    expect(edited.has('submit')).toBe(false);
  });

  test('maps a loaded class change request into a draft', () => {
    const detail: RequestDetail = {
      id: sampleId,
      code: 'DT-000001',
      kind: 'CLASS_CHANGE',
      status: 'DRAFT',
      title: 'Đổi lịch',
      content: 'Bận họp',
      author: { id: sampleId, name: 'GV' },
      faculty: { id: facultyId, name: 'KHMT' },
      department: { id: departmentId, name: 'BM' },
      startsOn: null,
      endsOn: null,
      amount: null,
      studentName: null,
      student: null,
      createdAt: '2026-12-20T08:00:00Z',
      current: null,
      cancelRequestedAt: null,
      cancelReason: null,
      absence: null,
      classCheck: null,
      classChange: {
        semesterId: sampleId,
        semesterCode: '20261',
        classCode: 'CS101',
        oldDate: '2026-12-21',
        oldFirstPeriod: 4,
        oldLastPeriod: 6,
        newDate: '2026-12-23',
        newFirstPeriod: 1,
        newLastPeriod: 3,
        newRoom: 'C301',
      },
      fileName: null,
      version: 'v1',
      steps: [],
      actions: { canEdit: true, canSubmit: true, canWithdraw: true, canDecide: false, canCopy: false, canCancel: false, canSettleCancel: false },
    };
    const draft = requestDraftOf(detail);
    expect(draft.sessionKey).toBe('1:4');
    expect(draft.newRoom).toBe('C301');
    expect(requestFormBody(draft, { mode: 'edit', file: null, version: 'v1' }).get('oldFirstPeriod')).toBe('4');
  });
});

describe('query and delegation helpers', () => {
  test('builds request list paths and toggles strip groups', () => {
    expect(requestsPath(emptyRequestsQuery, true)).toBe('/requests?mine=true&page=1&pageSize=20');
    expect(requestsPath({ ...emptyRequestsQuery, waiting: 'true' }, false))
      .toBe('/requests?waiting=true&page=1&pageSize=20');
    expect(toggleRequestGroup(emptyRequestsQuery, { overdue: 'true' }))
      .toEqual({ status: '', waiting: '', overdue: 'true' });
    expect(toggleRequestGroup({ ...emptyRequestsQuery, overdue: 'true' }, { overdue: 'true' }))
      .toEqual({ status: '', waiting: '', overdue: '' });
  });

  test('validates delegation draft dates and candidate', () => {
    const today = '2026-12-26';
    expect(firstOf(checkDelegation(emptyDelegationDraft(today), today))).toContain(roleLabels.ViceDean);
    expect(firstOf(checkDelegation({ viceDeanId: sampleId, startsOn: '2026-12-25', endsOn: '2026-12-26', covers: 'REQUESTS' }, today)))
      .toContain('hôm nay');
    expect(firstOf(checkDelegation({ viceDeanId: sampleId, startsOn: today, endsOn: '2026-12-25', covers: 'REQUESTS' }, today)))
      .toContain('ngày bắt đầu');
    expect(firstOf(checkDelegation({ viceDeanId: sampleId, startsOn: today, endsOn: '2026-12-30', covers: 'ALL' }, today))).toBe('');
  });
});
