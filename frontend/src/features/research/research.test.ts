import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { nameNumber } from '../../shared/faculty-numbers';
import { roleLabels } from '../../shared/roles';
import { describeAuthorDecision, describeWaitingBadge, describeWithdrawRequest, joinRequestedNotice, matchStateOf } from './author-requests';
import { declarationBody, editFormValues, emptyDeclaration, checkDeclaration } from './declaration-form';
import type { Declaration } from './declaration-form';
import { canDecideOutputs, canDeclare, canExportOutputs, canSeeOutputs } from './research-access';
import { doiAddress } from './research-api';
import type { OutputMatch } from './research-api';
import { emptyOutputsQuery, outputsExportPath, outputsPath } from './research-query';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';

const pdf = new File(['%PDF-'], 'a.pdf');
const complete: Declaration = { academicYear: '2026', category: 'SCOPUS', title: ' Tên ', doiOrCode: '', issnIsbn: '', role: 'CO_AUTHOR', totalAuthors: '3' };

describe('declaration', () => {
  test('is complete with the required fields and a file', () => {
    expect(firstOf(checkDeclaration(complete, pdf, false))).toBe('');
    expect(firstOf(checkDeclaration(emptyDeclaration('2026'), pdf, false))).toContain('loại công trình');
    expect(firstOf(checkDeclaration({ ...complete, title: '  ' }, pdf, false))).toContain('tên công trình');
  });

  test('needs a file only when there is no evidence yet', () => {
    expect(firstOf(checkDeclaration(complete, null, false))).toContain('PDF');
    expect(firstOf(checkDeclaration(complete, null, true))).toBe('');
    expect(firstOf(checkDeclaration(complete, new File(['x'], 'a.docx'), true))).toContain('PDF');
  });

  test.each(['', '0', '-1', '2,5', '5001'])('refuses %j authors', totalAuthors => {
    expect(firstOf(checkDeclaration({ ...complete, totalAuthors }, pdf, false))).toContain('Tổng số tác giả');
  });

  test('has a lead author when there is one author', () => {
    expect(firstOf(checkDeclaration({ ...complete, totalAuthors: '1' }, pdf, false))).toContain('tác giả chính');
  });

  test('sends trimmed fields, and the version only for a correction', () => {
    const form = declarationBody(complete, null, 'v1');
    expect([form.get('title'), form.get('version'), form.has('file')]).toEqual(['Tên', 'v1', false]);
    expect(declarationBody(complete, pdf).has('version')).toBe(false);
  });
});

test('people see and declare research by role and portfolio', () => {
  expect(canSeeOutputs({ role: 'ViceDean', portfolio: 'research' })).toBe(true);
  expect(canSeeOutputs({ role: 'ViceDean', portfolio: 'training' })).toBe(false);
  expect(canSeeOutputs({ role: 'Lecturer', portfolio: null })).toBe(false);
  expect(canDeclare({ role: 'Dean', portfolio: null })).toBe(true);
  expect(canDeclare({ role: 'Secretary', portfolio: null })).toBe(false);
  expect(canDecideOutputs({ role: 'Secretary', portfolio: null })).toBe(true);
  expect(canDecideOutputs({ role: 'Dean', portfolio: null })).toBe(true);
  expect(canDecideOutputs({ role: 'ViceDean', portfolio: 'research' })).toBe(true);
  expect(canDecideOutputs({ role: 'ViceDean', portfolio: 'training' })).toBe(false);
  expect(canDecideOutputs({ role: 'DepartmentHead', portfolio: null })).toBe(false);
  expect(canDecideOutputs({ role: 'Lecturer', portfolio: null })).toBe(false);
  expect(canDecideOutputs({ role: 'Admin', portfolio: null })).toBe(false);
});

test('the own list asks for own outputs only', () => {
  expect(outputsPath(emptyOutputsQuery, true)).toBe('/research-outputs?mine=true&page=1&pageSize=20');
  expect(outputsPath({ ...emptyOutputsQuery, status: 'PENDING' }, false)).toBe('/research-outputs?status=PENDING&page=1&pageSize=20');
  expect(outputsPath({ ...emptyOutputsQuery, category: 'INDEXED', waiting: 'true' }, false))
    .toBe('/research-outputs?category=INDEXED&waiting=true&page=1&pageSize=20');
  expect(outputsExportPath({ ...emptyOutputsQuery, status: 'PENDING', page: 3 })).toBe('/research-outputs/export?status=PENDING');
  expect(outputsExportPath({ ...emptyOutputsQuery, category: 'INDEXED', page: 2 })).toBe('/research-outputs/export?category=INDEXED');
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary', 'Lecturer'] as const).filter(canExportOutputs)).toEqual(['Dean']);
});

test('names missing numbers and links only a DOI', () => {
  expect(nameNumber('RESEARCH_HOURS_BOOK')).toBe('Số giờ cho loại Giáo trình');
  expect(nameNumber('LEAD_AUTHOR_SHARE')).toContain('tác giả chính');
  expect(doiAddress('10.1000/abc')).toBe('https://doi.org/10.1000/abc');
  expect(doiAddress('ĐT-2026-01')).toBeNull();
});

describe('co-author requests', () => {
  const baseMatch: OutputMatch = {
    id: 'out-1',
    status: 'PENDING',
    content: { academicYear: 2026, category: 'SCOPUS', title: 'Bài báo', doiOrCode: null, issnIsbn: null, totalAuthors: 2 },
    declaredBy: 'Nguyễn Văn A',
    isOwn: false,
    hasLead: true,
    linkedAuthors: 1,
    isWaiting: false,
  };

  test('chooses match state with waiting before approved or full', () => {
    expect(matchStateOf(baseMatch)).toEqual({ kind: 'can-request' });
    expect(matchStateOf({ ...baseMatch, isOwn: true, isWaiting: true })).toEqual({ kind: 'own', text: 'Bạn đã có tên trong công trình này.' });
    expect(matchStateOf({ ...baseMatch, isWaiting: true, status: 'APPROVED', linkedAuthors: 2 }))
      .toEqual({ kind: 'waiting', text: 'Đang chờ Nguyễn Văn A xác nhận' });
    expect(matchStateOf({ ...baseMatch, status: 'APPROVED' }).kind).toBe('approved');
    expect(matchStateOf({ ...baseMatch, linkedAuthors: 2 }).kind).toBe('full');
  });

  test('formats join request confirmation message', () => {
    expect(joinRequestedNotice('Nguyễn Văn A'))
      .toBe('Đã gửi yêu cầu. Nguyễn Văn A cần xác nhận trước khi bạn có tên trong công trình.');
  });

  test('describes confirm and decline dialogs and warns about recheck on verified output', () => {
    const request = { id: 'lec-1', name: 'Trần Thị B', role: 'CO_AUTHOR' as const };
    const confirmPending = describeAuthorDecision('confirm', request, 'PENDING');
    expect(confirmPending.endpoint).toBe('/authors/lec-1/confirm');
    expect(confirmPending.danger).toBe(false);
    expect(confirmPending.recheckNotice).toBeNull();

    const confirmVerified = describeAuthorDecision('confirm', request, 'VERIFIED');
    expect(confirmVerified.recheckNotice).toContain(roleLabels.Secretary);

    const decline = describeAuthorDecision('decline', request, 'VERIFIED');
    expect(decline.endpoint).toBe('/authors/lec-1/decline');
    expect(decline.danger).toBe(true);
    expect(decline.recheckNotice).toBeNull();
  });

  test('describes withdrawing an own request', () => {
    const withdraw = describeWithdrawRequest({ id: 'out-1', title: 'Bài báo X', declaredBy: 'Nguyễn Văn A' });
    expect(withdraw.endpoint).toBe('/research-outputs/out-1/join');
    expect(withdraw.confirmLabel).toBe('Rút yêu cầu');
    expect(withdraw.message).toContain('Bài báo X');
    expect(withdraw.message).toContain('Nguyễn Văn A');
  });

  test('distinguishes waiting author requests from review actions in list badges', () => {
    expect(describeWaitingBadge({ mayDecide: false, ownRole: 'FIRST_CORR', status: 'PENDING' })).toBeNull();
    expect(describeWaitingBadge({ mayDecide: true, ownRole: 'FIRST_CORR', status: 'PENDING' })).toBe('Có yêu cầu liên kết');
    expect(describeWaitingBadge({ mayDecide: true, ownRole: 'CO_AUTHOR', status: 'VERIFIED' })).toBe('Có yêu cầu liên kết');
    expect(describeWaitingBadge({ mayDecide: true, ownRole: null, status: 'PENDING' })).toBe('Chờ bạn kiểm tra');
    expect(describeWaitingBadge({ mayDecide: true, ownRole: null, status: 'VERIFIED' })).toBe('Chờ bạn duyệt');
  });

  test('tracks declaration text and chosen file name for unsaved edit warnings', () => {
    const initial = JSON.stringify(editFormValues(complete, null));
    expect(JSON.stringify(editFormValues({ ...complete, title: 'Khác' }, null))).not.toBe(initial);
    expect(JSON.stringify(editFormValues(complete, pdf))).not.toBe(initial);
    expect(JSON.stringify(editFormValues(complete, null))).toBe(initial);
  });
});
