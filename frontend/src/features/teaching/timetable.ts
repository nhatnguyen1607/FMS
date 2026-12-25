import type { ClassSession, Clash, SchoolChange } from './teaching-api';
import { formatNumber, notConfigured } from '../../shared/format-number';

export const weekdays = [1, 2, 3, 4, 5, 6, 7];

export function weekdayName(weekday: number): string {
  return weekday === 7 ? 'Chủ nhật' : `Thứ ${weekday + 1}`;
}

export function describePeriods({ firstPeriod, lastPeriod }: Pick<ClassSession, 'firstPeriod' | 'lastPeriod'>): string {
  return firstPeriod === lastPeriod ? `tiết ${firstPeriod}` : `tiết ${firstPeriod}–${lastPeriod}`;
}

export function describeClash({ classCode, room, ...session }: Clash): string {
  return `Lớp ${classCode}, phòng ${room}, ${weekdayName(session.weekday)}, ${describePeriods(session)}`;
}

export function describeSchoolChange({ kind, sessions }: SchoolChange): string {
  if (kind === 'REMOVED') return 'đã bỏ lớp';
  if (sessions === null) return 'đổi học phần, sĩ số hoặc loại lớp';
  const timetable = sessions.map(session => `${weekdayName(session.weekday)}, ${describePeriods(session)}, phòng ${session.room}`).join('; ');
  return `${kind === 'ADDED' ? 'lớp mới' : 'lịch mới'}: ${timetable}`;
}

export function describeHours(hours: number | null): string {
  return hours === null ? notConfigured : `${formatNumber(hours)} giờ`;
}
