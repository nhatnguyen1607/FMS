import { describe, expect, test } from 'vitest';
import { roleLabels } from '../shared/roles';
import type { Role } from '../shared/roles';
import { addressOf, hasScopeTabs, isShownBy, keepsAddressFilters, landing, menuFor, readView, resolveAdminTab, resolveNotificationLink, resolveView, screenOf, viewOf } from './navigation';
import type { Screen } from './navigation';

const ownId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const otherId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e02';

const activeAs = (role: Role) => ({ role, portfolio: role === 'ViceDean' ? 'training' as const : null });

const person = (role: Role) => ({ id: ownId, activeAssignment: activeAs(role) });

function labels(role: Role, ...otherRoles: Role[]) {
  const assignments = [role, ...otherRoles].map(held => ({ role: held }));
  return menuFor({ id: ownId, activeAssignment: activeAs(role), assignments }).map(group => [group.label, ...group.items.map(item => item.label)]);
}

describe('menuFor', () => {
  test('Admin IT sees the system and nothing of the daily work', () => {
    expect(labels('Admin')).toEqual([
      ['Tổng quan', 'Tổng quan'],
      ['Danh mục', 'Khoa', 'Bộ môn', 'Dữ liệu các phòng'],
      ['Phòng Lab', 'Phòng và thiết bị'],
      ['Người dùng', 'Người dùng và quyền', 'Lịch sử thao tác'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test('a Dean does not see the faculty catalogue', () => {
    expect(labels('Dean')).toEqual([
      ['Tổng quan', 'Tổng quan'],
      ['Danh mục', 'Bộ môn'],
      ['Giảng dạy', 'Phân công giảng dạy', 'Học phần', 'Chương trình đào tạo', 'Đề cương học phần', 'Lịch dạy của tôi'],
      ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'],
      ['Nghiên cứu', 'Kê khai nghiên cứu', 'Sinh viên nghiên cứu', 'Hội thảo khoa học'],
      ['Định mức giờ', 'Giờ cả năm', 'Hệ số và định mức'],
      ['E-Office', 'Đơn từ', 'Ủy quyền'],
      ['Phòng Lab', 'Phòng và thiết bị', 'Lịch đặt phòng', 'Phiếu báo hỏng'],
      ['Cố vấn học tập', 'Lớp sinh viên', 'Kết quả học tập', 'Học bổng', 'Phổ điểm', 'Sổ tay cố vấn'],
      ['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi'],
      ['Người dùng', 'Người dùng và quyền'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test.each<Role>(['ViceDean', 'DepartmentHead'])('%s sees the teaching, the theses, the research, the hours, the e-office, the lecturers and the own profile', role => {
    expect(labels(role)).toEqual([
      ['Tổng quan', 'Tổng quan'],
      ['Giảng dạy', 'Phân công giảng dạy', 'Học phần', 'Chương trình đào tạo', 'Đề cương học phần', 'Lịch dạy của tôi'],
      ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'],
      ['Nghiên cứu', role === 'DepartmentHead' ? 'Kê khai nghiên cứu' : 'Nghiên cứu của tôi', 'Sinh viên nghiên cứu', 'Hội thảo khoa học'],
      ['Định mức giờ', role === 'DepartmentHead' ? 'Giờ cả năm' : 'Giờ của tôi', 'Hệ số và định mức'],
      ['E-Office', 'Đơn từ'],
      ...(role === 'DepartmentHead' ? [['Phòng Lab', 'Phòng và thiết bị', 'Lịch đặt phòng', 'Phiếu báo hỏng']] : []),
      ...(role === 'ViceDean'
        ? [['Cố vấn học tập', 'Lớp sinh viên', 'Kết quả học tập', 'Học bổng', 'Phổ điểm', 'Sổ tay cố vấn']]
        : [['Cố vấn học tập', 'Lớp sinh viên', 'Phổ điểm', 'Sổ tay cố vấn']]),
      ['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi'],
      ['Tài khoản', 'Thông tin tài khoản'],
    ]);
  });

  test('a Lecturer sees only syllabuses and the own timetable, theses, research, hours, requests, labs, profile and account', () => {
    expect(labels('Lecturer')).toEqual([['Tổng quan', 'Tổng quan'], ['Giảng dạy', 'Đề cương học phần', 'Lịch dạy của tôi'], ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'], ['Nghiên cứu', 'Nghiên cứu của tôi', 'Sinh viên nghiên cứu', 'Hội thảo khoa học'], ['Định mức giờ', 'Giờ của tôi', 'Hệ số và định mức'], ['E-Office', 'Đơn của tôi'], ['Phòng Lab', 'Phòng và thiết bị', 'Lịch đặt phòng', 'Phiếu báo hỏng'], ['Cố vấn học tập', 'Lớp sinh viên', 'Kết quả học tập', 'Học bổng', 'Sổ tay cố vấn'], ['Nhân sự', 'Hồ sơ của tôi'], ['Tài khoản', 'Thông tin tài khoản']]);
  });

  test('one place in the menu leads to the records of the unit and to the own ones', () => {
    const menu = menuFor({ ...person('DepartmentHead'), assignments: [] });
    const requests = menu.flatMap(group => group.items).find(item => item.screen === 'requests')!;
    expect(isShownBy(requests, 'my-requests')).toBe(true);
    expect(isShownBy(requests, 'requests')).toBe(true);
    expect(isShownBy(requests, null)).toBe(false);
    expect(['requests', 'my-requests', 'outputs', 'my-research', 'workloads', 'my-workload'].every(screen => hasScopeTabs(screen as Screen, menu))).toBe(true);
    expect(hasScopeTabs('delegations', menu)).toBe(false);
    expect(hasScopeTabs('my-requests', menuFor({ ...person('Lecturer'), assignments: [] }))).toBe(false);
  });

  test('a Secretary has an own profile only with an academic role in another assignment', () => {
    expect(labels('Secretary')).toEqual([['Tổng quan', 'Tổng quan'], ['Giảng dạy', 'Phân công giảng dạy', 'Học phần', 'Chương trình đào tạo', 'Đề cương học phần'], ['Khóa luận', 'Khóa luận tốt nghiệp', 'Hội đồng bảo vệ'], ['Nghiên cứu', 'Kê khai nghiên cứu', 'Sinh viên nghiên cứu', 'Hội thảo khoa học'], ['Định mức giờ', 'Hệ số và định mức'], ['E-Office', 'Đơn từ'], ['Phòng Lab', 'Phòng và thiết bị', 'Lịch đặt phòng', 'Phiếu báo hỏng'], ['Cố vấn học tập', 'Lớp sinh viên', 'Kết quả học tập', 'Học bổng', 'Phổ điểm', 'Sổ tay cố vấn'], ['Nhân sự', roleLabels.Lecturer], ['Tài khoản', 'Thông tin tài khoản']]);
    expect(labels('Secretary', 'Lecturer')[8]).toEqual(['Nhân sự', roleLabels.Lecturer, 'Hồ sơ của tôi']);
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
  test.each(['/dashboard', '/profile', '/notifications', '/history', '/lecturers', `/lecturers/${ownId}`, '/administration', '/courses', '/my-teaching', '/teaching-plans', `/teaching-plans/${ownId}`,
    '/theses', `/theses/${ownId}`, '/thesis-councils', `/thesis-councils/${ownId}`,
    '/research-outputs', `/research-outputs/${ownId}`, '/my-research', '/student-projects', `/student-projects/${ownId}`, '/conferences', `/conferences/${ownId}`,
    '/faculty-rules', '/workloads', '/my-workload',
    '/programs', `/programs/${ownId}`, '/syllabuses', `/syllabuses/${ownId}`,
    '/requests', `/requests/${ownId}`, '/my-requests', '/delegations',
    '/labs', `/labs/${ownId}`, '/lab-bookings', `/lab-bookings/${ownId}`, '/equipment-reports', `/equipment-reports/${ownId}`,
    '/student-classes', `/student-classes/${ownId}`, '/student-results', `/student-results/${ownId}`, '/scholarships',
    '/grades', `/grades/${ownId}`, `/grades/${ownId}?semesterId=${otherId}`,
    '/advising-notes', `/advising-notes/${ownId}`])('%s opens the same address again', address => {
    expect(addressOf(readView(address, null))).toBe(address);
  });

  test('root opens /dashboard and every role lands on /dashboard', () => {
    expect(addressOf(readView('/', null))).toBe('/dashboard');
    expect(screenOf(viewOf('dashboard', { id: ownId }), person('Lecturer'))).toBe('dashboard');
    expect(resolveView(activeAs('Lecturer'), readView('/administration', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Admin'), readView('/administration', { tab: 'people' }))).toEqual({ area: 'administration', tab: 'people' });
    expect(resolveView(activeAs('Dean'), readView('/administration', { tab: 'departments' }))).toEqual({ area: 'administration', tab: 'departments' });
  });

  test('notifications open for every role and history opens for Admin only', () => {
    const notifications = readView('/notifications', null);
    const history = readView('/history', null);
    expect(resolveView(activeAs('Lecturer'), notifications)).toEqual({ area: 'notifications' });
    expect(resolveView(activeAs('Admin'), history)).toEqual({ area: 'history' });
    expect(resolveView(activeAs('Dean'), history)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Secretary'), history)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), history)).toEqual({ area: 'dashboard' });
  });

  test('reads the administration tab from a link until the history has one', () => {
    expect(readView('/administration', null, '?tab=people&status=MISSING')).toEqual({ area: 'administration', tab: 'people' });
    expect(readView('/administration', { tab: 'departments' }, '?tab=people')).toEqual({ area: 'administration', tab: 'departments' });
    expect(resolveView(activeAs('Admin'), readView('/administration', null, '?tab=unknown'))).toEqual({ area: 'administration', tab: 'faculties' });
  });

  test('reads the administration tab from the history', () => {
    expect(readView('/administration', { tab: 'people' })).toEqual({ area: 'administration', tab: 'people' });
  });

  test.each<[Role, string]>([['Admin', '/dashboard'], ['Dean', '/dashboard'], ['ViceDean', '/dashboard'], ['DepartmentHead', '/dashboard'], ['Secretary', '/dashboard'], ['Lecturer', '/dashboard']])(
    '%s lands on %s', (role, address) => expect(addressOf(resolveView(activeAs(role), landing))).toBe(address),
  );

  test('the list opens for a role that may see it and sends the others to their landing screen', () => {
    const list = readView('/lecturers', null);
    expect(resolveView(activeAs('Secretary'), list)).toEqual({ area: 'lecturers', lecturerId: null });
    expect(resolveView(activeAs('Lecturer'), list)).toEqual({ area: 'dashboard' });
  });

  test('a profile address stays open for every role, the server decides', () => {
    expect(resolveView(activeAs('Lecturer'), readView(`/lecturers/${ownId}`, null))).toEqual({ area: 'lecturers', lecturerId: ownId });
  });

  test('teaching screens follow the role and the portfolio', () => {
    const plans = readView('/teaching-plans', null);
    expect(resolveView(activeAs('ViceDean'), plans)).toEqual({ area: 'plans', planId: null });
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, plans)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), readView(`/teaching-plans/${otherId}`, null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Secretary'), readView('/my-teaching', null))).toEqual({ area: 'dashboard' });
  });

  test.each<'training' | 'research' | 'facilities' | null>(['training', 'research', 'facilities', null])(
    'every Vice Dean portfolio (%s) gets Lịch dạy của tôi in menu, route and notifications', portfolio => {
      const active = { role: 'ViceDean', portfolio } as const;
      const teachingGroup = menuFor({ id: ownId, activeAssignment: active, assignments: [{ role: 'ViceDean' }] })
        .find(group => group.label === 'Giảng dạy');
      expect(teachingGroup?.items.some(item => item.screen === 'my-teaching' && item.label === 'Lịch dạy của tôi')).toBe(true);
      expect(resolveView(active, readView('/my-teaching', null))).toEqual({ area: 'my-teaching' });
      const viceDeanSession = { activeAssignment: active, assignments: [{ role: 'ViceDean' as const }] };
      for (const recordType of ['own_teaching', 'course_sections']) {
        expect(resolveNotificationLink(viceDeanSession, recordType, otherId, 'Lớp')).toMatchObject({ kind: 'open', href: '/my-teaching' });
      }
    },
  );

  test('the Vice Dean for facilities has no screens of the other portfolios', () => {
    const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
    for (const address of ['/teaching-plans', `/theses/${ownId}`, '/research-outputs']) {
      expect(resolveView(facilities, readView(address, null))).toEqual({ area: 'dashboard' });
    }
  });

  test('theses and councils open for every role except the Vice Dean for research', () => {
    const thesis = readView(`/theses/${ownId}`, null);
    expect(resolveView(activeAs('Lecturer'), thesis)).toEqual({ area: 'theses', id: ownId });
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, thesis)).toEqual({ area: 'dashboard' });
    expect(screenOf({ area: 'councils', id: ownId }, person('Lecturer'))).toBe('councils');
  });

  test('the list of outputs opens for reviewers, one output and the own outputs for whoever declares', () => {
    const list = readView('/research-outputs', null);
    const output = readView(`/research-outputs/${otherId}`, null);
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, list)).toEqual({ area: 'outputs', id: null });
    expect(resolveView(activeAs('ViceDean'), list)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), output)).toEqual({ area: 'outputs', id: otherId });
    expect(resolveView(activeAs('Secretary'), readView('/my-research', null))).toEqual({ area: 'dashboard' });
    expect(screenOf({ area: 'outputs', id: otherId }, person('Lecturer'))).toBe('my-research');
    expect(screenOf({ area: 'outputs', id: otherId }, person('Dean'))).toBe('outputs');
  });

  test('student projects and conferences open for every role and portfolio except Admin IT', () => {
    const roles: readonly { role: Role; portfolio: 'training' | 'research' | 'facilities' | null }[] = [
      { role: 'Dean', portfolio: null },
      { role: 'ViceDean', portfolio: 'training' },
      { role: 'ViceDean', portfolio: 'research' },
      { role: 'ViceDean', portfolio: 'facilities' },
      { role: 'ViceDean', portfolio: null },
      { role: 'DepartmentHead', portfolio: null },
      { role: 'Secretary', portfolio: null },
      { role: 'Lecturer', portfolio: null },
    ];
    for (const active of roles) {
      expect(resolveView(active, readView('/student-projects', null))).toEqual({ area: 'student-projects', id: null });
      expect(resolveView(active, readView(`/student-projects/${otherId}`, null))).toEqual({ area: 'student-projects', id: otherId });
      expect(resolveView(active, readView('/conferences', null))).toEqual({ area: 'conferences', id: null });
      expect(resolveView(active, readView(`/conferences/${otherId}`, null))).toEqual({ area: 'conferences', id: otherId });
    }
    expect(screenOf({ area: 'student-projects', id: otherId }, person('Lecturer'))).toBe('student-projects');
    expect(screenOf({ area: 'conferences', id: otherId }, person('Secretary'))).toBe('conferences');
  });

  test('yearly hours of others open for the Dean and the department head, the own ones for academic roles', () => {
    const list = readView('/workloads', null);
    expect(resolveView(activeAs('DepartmentHead'), list)).toEqual({ area: 'workloads' });
    expect(resolveView(activeAs('ViceDean'), list)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Secretary'), readView('/my-workload', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Secretary'), readView('/faculty-rules', null))).toEqual({ area: 'faculty-rules' });
  });

  test('programmes stay closed for a Lecturer, syllabuses only for the Vice Dean for research', () => {
    const program = readView(`/programs/${ownId}`, null);
    const syllabus = readView(`/syllabuses/${ownId}`, null);
    expect(resolveView(activeAs('DepartmentHead'), program)).toEqual({ area: 'programs', id: ownId });
    expect(resolveView(activeAs('Lecturer'), program)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), syllabus)).toEqual({ area: 'syllabuses', id: ownId });
    expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, syllabus)).toEqual({ area: 'dashboard' });
  });

  test('E-Office screens follow role scope and delegations stay Dean only', () => {
    const list = readView('/requests', null);
    const request = readView(`/requests/${otherId}`, null);
    const own = readView('/my-requests', null);
    const delegations = readView('/delegations', null);
    expect(resolveView({ role: 'ViceDean', portfolio: 'facilities' }, list)).toEqual({ area: 'requests', id: null });
    expect(resolveView(activeAs('Lecturer'), list)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), request)).toEqual({ area: 'requests', id: otherId });
    expect(resolveView(activeAs('Lecturer'), own)).toEqual({ area: 'my-requests' });
    expect(resolveView(activeAs('Secretary'), own)).toEqual({ area: 'my-requests' });
    expect(resolveView(activeAs('Dean'), own)).toEqual({ area: 'dashboard' });
    expect(resolveView({ ...activeAs('Dean'), actingUntil: '2026-12-31' }, delegations)).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Dean'), delegations)).toEqual({ area: 'delegations' });
    expect(resolveView(activeAs('Admin'), delegations)).toEqual({ area: 'dashboard' });
    expect(screenOf({ area: 'requests', id: otherId }, person('Lecturer'))).toBe('my-requests');
    expect(screenOf({ area: 'requests', id: otherId }, person('Dean'))).toBe('requests');
  });

  test('labs screens open for facilities ViceDean and stay closed for other portfolios', () => {
    const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
    for (const address of ['/labs', `/labs/${ownId}`, '/lab-bookings', `/lab-bookings/${ownId}`, '/equipment-reports']) {
      expect(addressOf(resolveView(facilities, readView(address, null)))).toBe(address);
      expect(resolveView(activeAs('ViceDean'), readView(address, null))).toEqual({ area: 'dashboard' });
      expect(resolveView({ role: 'ViceDean', portfolio: 'research' }, readView(address, null))).toEqual({ area: 'dashboard' });
    }
    expect(menuFor({ id: ownId, activeAssignment: facilities, assignments: [{ role: 'ViceDean' }] })
      .some(group => group.label === 'Phòng Lab')).toBe(true);
    expect(menuFor({ id: ownId, activeAssignment: activeAs('ViceDean'), assignments: [{ role: 'ViceDean' }] })
      .some(group => group.label === 'Phòng Lab')).toBe(false);
  });

  test('advising screens follow role and portfolio scope', () => {
    const training = activeAs('ViceDean');
    const research = { role: 'ViceDean', portfolio: 'research' } as const;
    const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
    expect(resolveView(training, readView('/student-results', null))).toEqual({ area: 'student-results', id: null });
    expect(resolveView(training, readView('/scholarships', null))).toEqual({ area: 'scholarships' });
    expect(resolveView(activeAs('Dean'), readView('/scholarships', null))).toEqual({ area: 'scholarships' });
    expect(resolveView(activeAs('Secretary'), readView('/scholarships', null))).toEqual({ area: 'scholarships' });
    expect(resolveView(activeAs('Lecturer'), readView('/scholarships', null))).toEqual({ area: 'scholarships' });
    expect(resolveView(training, readView(`/grades/${ownId}?semesterId=${otherId}`, null)))
      .toEqual({ area: 'grades', courseId: ownId, semesterId: otherId });
    expect(resolveView(activeAs('DepartmentHead'), readView('/student-results', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('DepartmentHead'), readView('/scholarships', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('DepartmentHead'), readView('/grades', null))).toEqual({ area: 'grades', courseId: null, semesterId: null });
    expect(resolveView(activeAs('Lecturer'), readView('/grades', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Lecturer'), readView('/student-results', null))).toEqual({ area: 'student-results', id: null });
    expect(resolveView(activeAs('Admin'), readView('/student-results', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Admin'), readView('/scholarships', null))).toEqual({ area: 'dashboard' });
    expect(resolveView(activeAs('Admin'), readView('/grades', null))).toEqual({ area: 'dashboard' });
    for (const portfolio of [research, facilities]) {
      for (const address of ['/student-classes', '/student-results', '/scholarships', '/grades', '/advising-notes']) {
        expect(resolveView(portfolio, readView(address, null))).toEqual({ area: 'dashboard' });
      }
    }
  });

  test('Admin IT opens no list and no record of the daily work', () => {
    for (const address of ['/teaching-plans', '/courses', '/my-teaching', '/theses', '/thesis-councils', '/research-outputs', '/student-projects', '/conferences',
      '/faculty-rules', '/workloads', '/programs', '/syllabuses', '/requests', '/lab-bookings', '/equipment-reports', '/student-classes', '/advising-notes', '/lecturers']) {
      expect(resolveView(activeAs('Admin'), readView(address, null)), address).toEqual({ area: 'dashboard' });
    }
    for (const list of ['/teaching-plans', '/theses', '/thesis-councils', '/research-outputs', '/student-projects', '/conferences', '/programs', '/syllabuses',
      '/requests', '/lab-bookings', '/equipment-reports', '/student-classes', '/advising-notes']) {
      expect(resolveView(activeAs('Admin'), readView(`${list}/${otherId}`, null)), list).toEqual({ area: 'dashboard' });
    }
    for (const address of ['/labs', `/labs/${otherId}`]) expect(addressOf(resolveView(activeAs('Admin'), readView(address, null)))).toBe(address);
  });

  test('marks the own profile and the list in the menu', () => {
    expect(screenOf(viewOf('my-profile', { id: ownId }), person('Dean'))).toBe('my-profile');
    expect(screenOf({ area: 'lecturers', lecturerId: otherId }, person('Dean'))).toBe('lecturers');
    expect(screenOf(viewOf('departments', { id: ownId }), person('Dean'))).toBe('departments');
    expect(screenOf(viewOf('notifications', { id: ownId }), person('Lecturer'))).toBe('notifications');
    expect(screenOf(viewOf('history', { id: ownId }), person('Admin'))).toBe('history');
  });

  test('keeps address filters on list views and not on detail or administration views', () => {
    const listViews = [
      { area: 'notifications' },
      { area: 'history' },
      { area: 'administration', tab: 'people' },
      { area: 'courses' },
      { area: 'my-research' },
      { area: 'workloads' },
      { area: 'my-requests' },
      { area: 'scholarships' },
      { area: 'lecturers', lecturerId: null },
      { area: 'plans', planId: null },
      { area: 'grades', courseId: null, semesterId: null },
      { area: 'theses', id: null },
      { area: 'councils', id: null },
      { area: 'outputs', id: null },
      { area: 'student-projects', id: null },
      { area: 'conferences', id: null },
      { area: 'syllabuses', id: null },
      { area: 'requests', id: null },
      { area: 'labs', id: null },
      { area: 'lab-bookings', id: null },
      { area: 'equipment-reports', id: null },
      { area: 'student-classes', id: null },
      { area: 'student-results', id: null },
      { area: 'advising-notes', id: null },
    ] as const;
    for (const view of listViews) expect(keepsAddressFilters(view)).toBe(true);

    const nonFilterViews = [
      { area: 'dashboard' },
      { area: 'administration', tab: 'faculties' },
      { area: 'administration', tab: 'departments' },
      { area: 'administration', tab: 'school-data' },
      { area: 'account' },
      { area: 'my-teaching' },
      { area: 'programs', id: null },
      { area: 'programs', id: ownId },
      { area: 'faculty-rules' },
      { area: 'my-workload' },
      { area: 'delegations' },
      { area: 'lecturers', lecturerId: ownId },
      { area: 'plans', planId: ownId },
      { area: 'grades', courseId: ownId, semesterId: otherId },
      { area: 'theses', id: ownId },
      { area: 'requests', id: ownId },
    ] as const;
    for (const view of nonFilterViews) expect(keepsAddressFilters(view)).toBe(false);
  });
});

describe('resolveNotificationLink', () => {
  const session = (role: Role, ...otherRoles: Role[]) => ({
    activeAssignment: activeAs(role),
    assignments: [role, ...otherRoles].map(held => ({ role: held })),
  });

  test.each<[string, string]>([
    ['teaching_plans', `/teaching-plans/${otherId}`],
    ['theses', `/theses/${otherId}`],
    ['thesis_councils', `/thesis-councils/${otherId}`],
    ['research_outputs', `/research-outputs/${otherId}`],
    ['student_projects', `/student-projects/${otherId}`],
    ['conferences', `/conferences/${otherId}`],
    ['syllabuses', `/syllabuses/${otherId}`],
    ['faculty_rules', '/faculty-rules'],
    ['lecturer_workloads', '/my-workload'],
    ['requests', `/requests/${otherId}`],
    ['delegations', '/requests'],
    ['lab_rooms', `/labs/${otherId}`],
    ['lab_equipment', `/labs/${otherId}`],
    ['lab_bookings', `/lab-bookings/${otherId}`],
    ['equipment_reports', `/equipment-reports/${otherId}`],
    ['student_classes', `/student-classes/${otherId}`],
    ['advising_entries', `/advising-notes/${otherId}`],
  ])('maps %s to %s for a Dean', (recordType, expectedHref) => {
    const link = resolveNotificationLink(session('Dean'), recordType, otherId, 'Bản ghi');
    expect(link).toMatchObject({ kind: 'open', href: expectedHref });
  });

  test('returns none when record is gone or type is unknown', () => {
    expect(resolveNotificationLink(session('Dean'), 'theses', otherId, null)).toEqual({ kind: 'none' });
    expect(resolveNotificationLink(session('Dean'), 'unknown_type', otherId, 'Tên')).toEqual({ kind: 'none' });
  });

  test('asks to switch scope only when the person has multiple assignments', () => {
    expect(resolveNotificationLink(session('Lecturer'), 'teaching_plans', otherId, 'KH')).toEqual({ kind: 'none' });
    for (const recordType of ['own_teaching', 'course_sections'])
      expect(resolveNotificationLink(session('Lecturer'), recordType, otherId, 'KH')).toMatchObject({ kind: 'open', href: '/my-teaching' });
    expect(resolveNotificationLink(session('Lecturer', 'DepartmentHead'), 'teaching_plans', otherId, 'KH')).toEqual({ kind: 'switch-scope' });
    expect(resolveNotificationLink(session('Secretary'), 'lecturer_workloads', otherId, 'Giờ')).toEqual({ kind: 'none' });
    expect(resolveNotificationLink(session('Secretary', 'Lecturer'), 'lecturer_workloads', otherId, 'Giờ')).toEqual({ kind: 'switch-scope' });
    expect(resolveNotificationLink(session('ViceDean'), 'delegations', otherId, 'Ủy quyền')).toMatchObject({ kind: 'open', href: '/requests' });
    expect(resolveNotificationLink(session('Lecturer'), 'delegations', otherId, 'Ủy quyền')).toEqual({ kind: 'none' });
    expect(resolveNotificationLink(session('Lecturer', 'ViceDean'), 'delegations', otherId, 'Ủy quyền')).toEqual({ kind: 'switch-scope' });
  });
});
