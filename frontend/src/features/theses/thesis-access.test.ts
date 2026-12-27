import { expect, test } from 'vitest';
import { canExportTheses, canRegister, canSeeTheses } from './thesis-access';

test('the Vice Dean for research and Admin IT have no theses', () => {
  expect(canSeeTheses({ role: 'ViceDean', portfolio: 'research' })).toBe(false);
  expect(canSeeTheses({ role: 'Admin', portfolio: null })).toBe(false);
  expect(canSeeTheses({ role: 'ViceDean', portfolio: 'training' })).toBe(true);
  expect(canSeeTheses({ role: 'Lecturer', portfolio: null })).toBe(true);
});

test('the secretary and the head of a department register', () => {
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'] as const).filter(canRegister)).toEqual(['DepartmentHead', 'Secretary']);
});

test('only Dean and Secretary can export theses', () => {
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'] as const).filter(canExportTheses)).toEqual(['Dean', 'Secretary']);
});
