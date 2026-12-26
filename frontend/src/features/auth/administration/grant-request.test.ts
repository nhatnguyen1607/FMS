import { expect, test } from 'vitest';
import type { Department } from './administration-api';
import { buildGrantRequest, isGrantComplete, ownDepartmentIn } from './grant-request';
import type { GrantChoice } from './grant-request';

const departments: Department[] = [
  { id: 'cnpm', facultyId: 'khmt', facultyName: 'Khoa học máy tính', name: 'Công nghệ phần mềm', userCount: 1 },
];
const choice: GrantChoice = { role: 'Lecturer', facultyId: 'khmt', departmentId: 'cnpm', portfolio: 'training' };

test('prefills the own department only inside its faculty', () => {
  expect(ownDepartmentIn('khmt', { departmentId: 'cnpm' }, departments)).toBe('cnpm');
  expect(ownDepartmentIn('ktso', { departmentId: 'cnpm' }, departments)).toBe('');
  expect(ownDepartmentIn('', { departmentId: null }, departments)).toBe('');
});

test('the department is optional for a lecturer and required for a department head', () => {
  expect(isGrantComplete({ ...choice, departmentId: '' })).toBe(true);
  expect(isGrantComplete({ ...choice, role: 'DepartmentHead', departmentId: '' })).toBe(false);
  expect(isGrantComplete({ ...choice, role: 'DepartmentHead' })).toBe(true);
});

test('every role except Admin needs a faculty', () => {
  expect(isGrantComplete({ ...choice, facultyId: '' })).toBe(false);
  expect(isGrantComplete({ ...choice, role: 'Admin', facultyId: '' })).toBe(true);
});

test('sends only what belongs to the role', () => {
  expect(buildGrantRequest(choice)).toEqual({ role: 'Lecturer', facultyId: 'khmt', departmentId: 'cnpm', portfolio: null });
  expect(buildGrantRequest({ ...choice, departmentId: '' }).departmentId).toBeNull();
  expect(buildGrantRequest({ ...choice, role: 'ViceDean' })).toEqual({ role: 'ViceDean', facultyId: 'khmt', departmentId: null, portfolio: 'training' });
  expect(buildGrantRequest({ ...choice, role: 'ViceDean', portfolio: 'facilities' }).portfolio).toBe('facilities');
  expect(buildGrantRequest({ ...choice, role: 'Admin' })).toEqual({ role: 'Admin', facultyId: null, departmentId: null, portfolio: null });
});
