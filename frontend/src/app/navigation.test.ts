import { describe, expect, test } from 'vitest';
import type { Role } from '../shared/roles';
import { menuFor, resolveAdminTab } from './navigation';

const labels = (role: Role) => menuFor(role).map(group => [group.label, ...group.items.map(item => item.label)]);

describe('menuFor', () => {
  test('Admin IT sees every group', () => {
    expect(labels('Admin')).toEqual([
      ['Danh mục', 'Khoa', 'Bộ môn'],
      ['Người dùng', 'Người dùng và quyền'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test('a Dean does not see the faculty catalogue', () => {
    expect(labels('Dean')).toEqual([
      ['Danh mục', 'Bộ môn'],
      ['Người dùng', 'Người dùng và quyền'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test.each<Role>(['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'])('%s sees only the own account', role => {
    expect(labels(role)).toEqual([['Tài khoản', 'Thông tin tài khoản']]);
  });
});

describe('resolveAdminTab', () => {
  test('opens the requested tab when the role may see it', () => {
    expect(resolveAdminTab('Admin', 'departments')).toBe('departments');
    expect(resolveAdminTab('Dean', 'departments')).toBe('departments');
  });

  test('falls back to the first screen of the role', () => {
    expect(resolveAdminTab('Admin', undefined)).toBe('faculties');
    expect(resolveAdminTab('Dean', undefined)).toBe('people');
    expect(resolveAdminTab('Dean', 'faculties')).toBe('people');
  });

  test('gives no administration screen to other roles', () => {
    expect(resolveAdminTab('Lecturer', 'people')).toBeNull();
  });
});
