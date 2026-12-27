import { expect, test } from 'vitest';
import type { Role } from '../../shared/roles';
import { canExportLecturers, canListLecturers, hasLecturerProfile } from './lecturer-access';

test.each<[Role, boolean, boolean]>([
  ['Admin', false, false],
  ['Dean', true, true],
  ['ViceDean', true, true],
  ['DepartmentHead', true, true],
  ['Secretary', true, false],
  ['Lecturer', false, true],
])('%s: list %s, own profile %s', (role, list, profile) => {
  expect(canListLecturers(role)).toBe(list);
  expect(hasLecturerProfile([{ role }])).toBe(profile);
});

test('only Dean and Secretary can export lecturers', () => {
  const roles: Role[] = ['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary', 'Lecturer'];
  expect(roles.filter(canExportLecturers)).toEqual(['Dean', 'Secretary']);
});

test('one academic role among several is enough for a profile', () => {
  expect(hasLecturerProfile([{ role: 'Admin' }, { role: 'Lecturer' }])).toBe(true);
  expect(hasLecturerProfile([])).toBe(false);
});
