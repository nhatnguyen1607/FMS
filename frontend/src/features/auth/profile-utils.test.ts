import { describe, expect, test } from 'vitest';
import type { Assignment } from './auth-api';
import { formatProfileDate, resolveProfileWorkplace, roleBadgeTone } from './profile-utils';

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

describe('profile utilities', () => {
  test('prefers the person own workplace when available', () => {
    const active = makeAssignment({ role: 'Dean', facultyId: 'ktso', facultyName: 'Kinh tế số', departmentName: 'TMĐT' });
    expect(resolveProfileWorkplace({ facultyName: 'Khoa học máy tính', departmentName: 'Bộ môn mẫu' }, active))
      .toEqual({ faculty: 'Khoa học máy tính', department: 'Bộ môn mẫu' });
    expect(resolveProfileWorkplace({ facultyName: 'Khoa học máy tính', departmentName: null }, active))
      .toEqual({ faculty: 'Khoa học máy tính', department: null });
  });

  test('falls back to active assignment scope when own workplace is missing', () => {
    const head = makeAssignment({ role: 'DepartmentHead', departmentId: 'bm-1', departmentName: 'Bộ môn mẫu' });
    expect(resolveProfileWorkplace({ facultyName: null, departmentName: null }, head))
      .toEqual({ faculty: 'Khoa học máy tính', department: 'Bộ môn mẫu' });

    const admin = makeAssignment({ role: 'Admin', facultyId: null, facultyName: null });
    expect(resolveProfileWorkplace({ facultyName: null, departmentName: null }, admin))
      .toEqual({ faculty: 'Toàn trường', department: null });
  });

  test('formats ISO dates as dd/MM/yyyy and rejects invalid input', () => {
    expect(formatProfileDate('2026-12-24T08:00:00Z')).toBe('24/12/2026');
    expect(formatProfileDate('2026-01-05T00:00:00Z')).toBe('05/01/2026');
    expect(formatProfileDate('not-a-date')).toBeNull();
  });

  test('assigns info tone to leadership/admin roles and neutral to others', () => {
    expect(roleBadgeTone('Admin')).toBe('info');
    expect(roleBadgeTone('Dean')).toBe('info');
    expect(roleBadgeTone('ViceDean')).toBe('info');
    expect(roleBadgeTone('DepartmentHead')).toBe('neutral');
    expect(roleBadgeTone('Lecturer')).toBe('neutral');
    expect(roleBadgeTone('Secretary')).toBe('neutral');
  });
});
