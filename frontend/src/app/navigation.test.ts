import { describe, expect, test } from 'vitest';
import { roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';
import { addressOf, landing, menuFor, readView, resolveAdminTab, resolveView, screenOf, viewOf } from './navigation';

const ownId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const otherId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e02';

const activeAs = (role: Role) => ({ role, portfolio: role === 'ViceDean' ? 'training' as const : null });

function labels(role: Role, ...otherRoles: Role[]) {
  const assignments = [role, ...otherRoles].map(held => ({ role: held }));
  return menuFor({ id: ownId, activeAssignment: activeAs(role), assignments }).map(group => [group.label, ...group.items.map(item => item.label)]);
}

describe('menuFor', () => {
  test('Admin IT sees every group', () => {
    expect(labels('Admin')).toEqual([
      ['Danh mục', 'Khoa', 'Bộ môn'],
      ['Giảng dạy', 'Phân công giảng dạy', 'Học phần'],
      ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'],
      ['Nhân sự', roleLabels.Lecturer],
      ['Người dùng', 'Người dùng và quyền'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test('a Dean does not see the faculty catalogue', () => {
    expect(labels('Dean')).toEqual([
      ['Danh mục', 'Bộ môn'],
      ['Giảng dạy', 'Phân công giảng dạy', 'Học phần', 'Lịch dạy của tôi'],
      ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'],
      ['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi'],
      ['Người dùng', 'Người dùng và quyền'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test.each<Role>(['ViceDean', 'DepartmentHead'])('%s sees the teaching, the theses, the lecturers and the own profile', role => {
    expect(labels(role)).toEqual([['Giảng dạy', 'Phân công giảng dạy', 'Học phần', 'Lịch dạy của tôi'], ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'], ['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi'], ['Tài khoản', 'Thông tin tài khoản']]);
  });

  test('a Lecturer sees only the own timetable, theses, profile and account', () => {
    expect(labels('Lecturer')).toEqual([['Giảng dạy', 'Lịch dạy của tôi'], ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'], ['Nhân sự', 'Hồ sơ của tôi'], ['Tài khoản', 'Thông tin tài khoản']]);
  });

  test('a Secretary has an own profile only with an academic role in another assignment', () => {
    expect(labels('Secretary')).toEqual([['Giảng dạy', 'Phân công giảng dạy', 'Học phần'], ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'], ['Nhân sự', roleLabels.Lecturer], ['Tài khoản', 'Thông tin tài khoản']]);
    expect(labels('Secretary', 'Lecturer')[2]).toEqual(['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi']);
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

describe('views and addresses', () => {
  test.each(['/profile', '/lecturers', `/lecturers/${ownId}`, '/administration', '/courses', '/my-teaching', '/teaching-plans', `/teaching-plans/${ownId}`,
    '/theses', `/theses/${ownId}`, '/thesis-councils', `/thesis-councils/${ownId}`])('%s opens the same address again', address => {
    expect(addressOf(readView(address, null))).toBe(address);
  });

  test('reads the administration tab from the history', () => {
    expect(readView('/administration', { tab: 'people' })).toEqual({ area: 'administration', tab: 'people' });
  });

  test.each<[Role, string]>([['Admin', '/administration'], ['Dean', '/administration'], ['Secretary', '/profile'], ['Lecturer', '/profile']])(
    '%s lands on %s', (role, address) => expect(addressOf(resolveView(activeAs(role), landing))).toBe(address),
  );

  test('the list opens for a role that may see it and sends the others to their landing screen', () => {
    const list = readView('/lecturers', null);
    expect(resolveView(activeAs('Secretary'), list)).toEqual({ area: 'lecturers', lecturerId: null });
    expect(resolveView(activeAs('Lecturer'), list)).toEqual({ area: 'account' });
  });

  test('a profile address stays open for every role, the server decides', () => {
    expect(resolveView(activeAs('Lecturer'), readView(`/lecturers/${ownId}`, null))).toEqual({ area: 'lecturers', lecturerId: ownId });
  });

  test('teaching screens follow the role and the portfolio', () => {
    const plans = readView('/teaching-plans', null);
    expect(resolveView(activeAs('ViceDean'), plans)).toEqual({ area: 'plans', planId: null });
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, plans)).toEqual({ area: 'account' });
    expect(resolveView(activeAs('Lecturer'), readView(`/teaching-plans/${otherId}`, null))).toEqual({ area: 'account' });
    expect(resolveView(activeAs('Secretary'), readView('/my-teaching', null))).toEqual({ area: 'account' });
  });

  test('theses and councils open for every role except the Vice Dean for research', () => {
    const thesis = readView(`/theses/${ownId}`, null);
    expect(resolveView(activeAs('Lecturer'), thesis)).toEqual({ area: 'theses', id: ownId });
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, thesis)).toEqual({ area: 'account' });
    expect(screenOf({ area: 'councils', id: ownId }, { id: ownId })).toBe('councils');
  });

  test('marks the own profile and the list in the menu', () => {
    expect(screenOf(viewOf('my-profile', { id: ownId }), { id: ownId })).toBe('my-profile');
    expect(screenOf({ area: 'lecturers', lecturerId: otherId }, { id: ownId })).toBe('lecturers');
    expect(screenOf(viewOf('departments', { id: ownId }), { id: ownId })).toBe('departments');
  });
});
