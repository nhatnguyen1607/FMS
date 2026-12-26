import { afterEach, describe, expect, test, vi } from 'vitest';
import { currentSemester, formatDay, semesterName, todayText } from './semesters';

const first = { id: '1', code: '20261', academicYear: 2026, startsOn: '2026-08-17', endsOn: '2027-01-17' };
const second = { id: '2', code: '20262', academicYear: 2026, startsOn: '2027-01-04', endsOn: '2027-06-20' };

test('names a semester and writes a day the Vietnamese way', () => {
  expect(semesterName('20261')).toBe('Học kỳ 1, 2026–2027');
  expect(formatDay('2026-08-17')).toBe('17/08/2026');
});

afterEach(() => { vi.useRealTimers(); });

test('today is the day in Vietnam, wherever the browser is', () => {
  vi.useFakeTimers({ now: new Date('2026-12-20T18:00:00Z') });
  expect(todayText()).toBe('2026-12-21');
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
