import { describe, expect, test } from 'vitest';
import type { Department } from './account-filters';
import { resolveAccountRowLocation } from './account-location';
import type { Assignment } from './auth-api';

const facultiesById = new Map<string, string>([
  ['khmt', 'Khoa học máy tính'],
  ['ktso', 'Kinh tế số'],
]);

const departments: Department[] = [
  { id: 'cnpm', facultyId: 'khmt', name: 'Công nghệ phần mềm' },
  { id: 'httt', facultyId: 'khmt', name: 'Hệ thống thông tin' },
  { id: 'tmdt', facultyId: 'ktso', name: 'Thương mại điện tử' },
];

const departmentsById = new Map(departments.map(department => [department.id, department]));

function makeAssignment(overrides: Partial<Assignment>): Assignment {
  return {
    id: 'a-1',
    role: 'Lecturer',
    facultyId: 'khmt',
    facultyName: 'Khoa học máy tính',
    departmentId: null,
    departmentName: null,
    portfolio: null,
    ...overrides,
  };
}

describe('resolveAccountRowLocation', () => {
  test('returns Toàn trường and no department for Admin IT even with an own department', () => {
    const admin = makeAssignment({ role: 'Admin', facultyId: null, facultyName: null });
    expect(resolveAccountRowLocation({ departmentId: 'cnpm' }, admin, facultiesById, departmentsById))
      .toEqual({ faculty: 'Toàn trường', department: null });
  });

  test('uses assignment faculty and department when the assignment specifies a department', () => {
    const head = makeAssignment({ role: 'DepartmentHead', departmentId: 'httt', departmentName: 'Hệ thống thông tin' });
    expect(resolveAccountRowLocation({ departmentId: 'cnpm' }, head, facultiesById, departmentsById))
      .toEqual({ faculty: 'Khoa học máy tính', department: 'Hệ thống thông tin' });
  });

  test('falls back to own department when it belongs to the same faculty as the assignment', () => {
    const lecturer = makeAssignment({ role: 'Lecturer' });
    expect(resolveAccountRowLocation({ departmentId: 'cnpm' }, lecturer, facultiesById, departmentsById))
      .toEqual({ faculty: 'Khoa học máy tính', department: 'Công nghệ phần mềm' });
  });

  test('does not show own department when it belongs to a different faculty', () => {
    const otherFacultyRole = makeAssignment({ role: 'Dean', facultyId: 'ktso', facultyName: 'Kinh tế số' });
    expect(resolveAccountRowLocation({ departmentId: 'cnpm' }, otherFacultyRole, facultiesById, departmentsById))
      .toEqual({ faculty: 'Kinh tế số', department: null });
  });

  test('returns null department when assignment has none and account has no own department', () => {
    const viceDean = makeAssignment({ role: 'ViceDean', portfolio: 'training' });
    expect(resolveAccountRowLocation({ departmentId: null }, viceDean, facultiesById, departmentsById))
      .toEqual({ faculty: 'Khoa học máy tính', department: null });
  });

  test('uses own department and its faculty when there is no assignment', () => {
    expect(resolveAccountRowLocation({ departmentId: 'tmdt' }, null, facultiesById, departmentsById))
      .toEqual({ faculty: 'Kinh tế số', department: 'Thương mại điện tử' });
  });

  test('returns nulls when there is neither assignment nor own department', () => {
    expect(resolveAccountRowLocation({ departmentId: null }, null, facultiesById, departmentsById))
      .toEqual({ faculty: null, department: null });
  });
});
