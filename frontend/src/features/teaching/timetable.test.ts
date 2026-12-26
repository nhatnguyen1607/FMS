import { describe, expect, test } from 'vitest';
import { describePeriods, weekdayName } from '../../shared/timetable';
import { describeClash, describeHours, describeSchoolChange } from './timetable';

describe('timetable words', () => {
  test('names weekdays the Vietnamese way', () => {
    expect([1, 6, 7].map(weekdayName)).toEqual(['Thứ 2', 'Thứ 7', 'Chủ nhật']);
  });

  test('describes periods and hours', () => {
    expect(describePeriods({ firstPeriod: 1, lastPeriod: 3 })).toBe('tiết 1–3');
    expect(describePeriods({ firstPeriod: 4, lastPeriod: 4 })).toBe('tiết 4');
    expect(describeHours(null)).toBe('Chưa cấu hình');
    expect(describeHours(0)).toBe('0 giờ');
  });

  test('describes a clash and every change of the training office', () => {
    const sessions = [{ weekday: 5, firstPeriod: 1, lastPeriod: 2, room: 'B2' }, { weekday: 7, firstPeriod: 4, lastPeriod: 4, room: 'B3' }];
    expect(describeClash({ classCode: 'K1', courseName: 'Lập trình', ...sessions[0] })).toBe('Lớp Lập trình (K1), phòng B2, Thứ 6, tiết 1–2');
    expect(describeSchoolChange({ classCode: 'K1', kind: 'CHANGED', sessions })).toBe('lịch mới: Thứ 6, tiết 1–2, phòng B2; Chủ nhật, tiết 4, phòng B3');
    expect(describeSchoolChange({ classCode: 'K1', kind: 'ADDED', sessions: [sessions[0]] })).toBe('lớp mới: Thứ 6, tiết 1–2, phòng B2');
    expect(describeSchoolChange({ classCode: 'K1', kind: 'CHANGED', sessions: null })).toBe('đổi học phần, sĩ số hoặc loại lớp');
    expect(describeSchoolChange({ classCode: 'K1', kind: 'REMOVED', sessions: null })).toBe('đã bỏ lớp');
  });
});
