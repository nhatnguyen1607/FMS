import { describe, expect, test } from 'vitest';
import { formatTime } from '../../shared/semesters';
import { buildDashboardLink, readDashboardAddress } from './dashboard-address';
import { lacksAllHours } from './dashboard-sources';
import type { DashboardWorkloadDepartment } from './dashboard-sources';
import { describeSchoolDataLoad, formatWaitingDuration, summarizeNames } from './dashboard-words';
import { sortByWaiting } from './pending-rows';

describe('dashboard address helpers', () => {
  test('recognizes /, /dashboard and /dashboard/', () => {
    expect(readDashboardAddress('/')).toEqual({ area: 'dashboard' });
    expect(readDashboardAddress('/dashboard')).toEqual({ area: 'dashboard' });
    expect(readDashboardAddress('/dashboard/')).toEqual({ area: 'dashboard' });
    expect(readDashboardAddress('/theses')).toBeNull();
  });

  test('preserves empty string params and omits null or undefined params', () => {
    expect(buildDashboardLink('/theses', { late: 'true', semesterId: '' })).toBe('/theses?late=true&semesterId=');
    expect(buildDashboardLink('/workloads', { year: '2026', departmentId: null, state: undefined })).toBe('/workloads?year=2026');
    expect(buildDashboardLink('/faculty-rules')).toBe('/faculty-rules');
  });
});

describe('dashboard wording helpers', () => {
  test('formats waiting durations in Vietnamese units', () => {
    const now = Date.parse('2026-12-26T12:00:00Z');
    expect(formatWaitingDuration(null, now)).toBe('—');
    expect(formatWaitingDuration('invalid', now)).toBe('—');
    expect(formatWaitingDuration('2026-12-26T11:59:40Z', now)).toBe('Vừa gửi');
    expect(formatWaitingDuration('2026-12-26T11:45:00Z', now)).toBe('15 phút');
    expect(formatWaitingDuration('2026-12-26T07:00:00Z', now)).toBe('5 giờ');
    expect(formatWaitingDuration('2026-12-23T12:00:00Z', now)).toBe('3 ngày');
  });

  test('shows at most two names and counts the rest', () => {
    expect(summarizeNames(['An', 'Bình', 'Chi'], 5)).toBe('An, Bình và 3 mục khác');
    expect(summarizeNames(['An', 'Bình'], 2)).toBe('An, Bình');
    expect(summarizeNames(['', '  '], 2)).toBe('');
  });

  test('puts the longest waiting first and unknown times last', () => {
    const sorted = sortByWaiting([
      { id: 'unknown', waitingSince: null },
      { id: 'newest', waitingSince: '2026-12-25T08:00:00Z' },
      { id: 'also unknown', waitingSince: null },
      { id: 'oldest', waitingSince: '2026-12-20T08:00:00+07:00' },
    ]);
    expect(sorted.map(({ id }) => id)).toEqual(['oldest', 'newest', 'unknown', 'also unknown']);
  });
});

test('says once that no hours can be counted, and only while that is true everywhere', () => {
  const place = (teaching: number | null, research: number | null) =>
    ({ teaching: { percent: teaching }, research: { percent: research } }) as DashboardWorkloadDepartment;
  expect(lacksAllHours({ departments: [place(null, null)], faculty: place(null, null) })).toBe(true);
  expect(lacksAllHours({ departments: [place(null, null), place(null, 40)], faculty: null })).toBe(false);
  expect(lacksAllHours({ departments: [], faculty: null })).toBe(false);
});

describe('describeSchoolDataLoad', () => {
  const at = '2026-12-26T17:00:00Z';

  test('reports when no load has happened yet', () => {
    expect(describeSchoolDataLoad([])).toEqual({
      value: 'Chưa nạp',
      detail: 'Chưa có lần nạp dữ liệu nào từ các phòng',
      tone: 'info',
    });
  });

  test('reports a refused load with problem count and danger tone', () => {
    expect(describeSchoolDataLoad([{ at, person: 'Nguyễn Văn A', received: null, problemCount: 12 }])).toEqual({
      value: 'Bị từ chối',
      detail: `${formatTime(at)} · Có 12 lỗi, chưa lưu dòng nào`,
      tone: 'danger',
    });
  });

  test('reports a received load at startup and by a person', () => {
    expect(describeSchoolDataLoad([{ at, person: null, received: { students: 1200, faculties: 2 }, problemCount: 0 }])).toEqual({
      value: 'Đã nạp',
      detail: `${formatTime(at)} · 1.202 dòng · Khi FMS khởi động`,
      tone: 'info',
    });
    expect(describeSchoolDataLoad([{ at, person: 'Nguyễn Văn A', received: { students: 5 }, problemCount: 0 }])).toEqual({
      value: 'Đã nạp',
      detail: `${formatTime(at)} · 5 dòng · Nguyễn Văn A`,
      tone: 'info',
    });
  });
});
