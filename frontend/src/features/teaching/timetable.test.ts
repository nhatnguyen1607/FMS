import { describe, expect, test } from 'vitest';
import { currentSemester, describeHours, describePeriods, formatDay, semesterName, weekdayName } from './timetable';

const first = { id: '1', code: '20261', academicYear: 2026, startsOn: '2026-08-17', endsOn: '2027-01-17' };
const second = { id: '2', code: '20262', academicYear: 2026, startsOn: '2027-01-04', endsOn: '2027-06-20' };

describe('timetable words', () => {
  test('names weekdays the Vietnamese way', () => {
    expect([1, 6, 7].map(weekdayName)).toEqual(['Thứ 2', 'Thứ 7', 'Chủ nhật']);
  });

  test('describes periods, semesters, days and hours', () => {
    expect(describePeriods({ firstPeriod: 1, lastPeriod: 3 })).toBe('tiết 1–3');
    expect(describePeriods({ firstPeriod: 4, lastPeriod: 4 })).toBe('tiết 4');
    expect(semesterName('20261')).toBe('Học kỳ 1, 2026–2027');
    expect(formatDay('2026-08-17')).toBe('17/08/2026');
    expect(describeHours(null)).toBe('Chưa cấu hình');
    expect(describeHours(0)).toBe('0 giờ');
  });
});

describe('currentSemester', () => {
  test('takes the latest one that has started', () => {
    expect(currentSemester([second, first], '2026-12-25')).toBe(first);
    expect(currentSemester([second, first], '2027-01-10')).toBe(second);
  });

  test('takes the first one before the year starts and nothing from an empty list', () => {
    expect(currentSemester([second, first], '2026-07-01')).toBe(first);
    expect(currentSemester([], '2026-07-01')).toBeUndefined();
  });
});
