import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { nameNumber } from '../../shared/faculty-numbers';
import { declarationBody, emptyDeclaration, checkDeclaration } from './declaration-form';
import type { Declaration } from './declaration-form';
import { canDecideOutputs, canDeclare, canExportOutputs, canSeeOutputs } from './research-access';
import { doiAddress } from './research-api';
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
