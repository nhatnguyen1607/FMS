import type { ClassSession, Clash, SchoolChange, Semester } from './teaching-api';
import { formatNumber } from '../../shared/format-number';

export const weekdays = [1, 2, 3, 4, 5, 6, 7];
export const notConfigured = 'Chưa cấu hình';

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

/** For example `20261` becomes "Học kỳ 1, 2026–2027". */
export function semesterName(code: string): string {
  const year = Number(code.slice(0, 4));
  return `Học kỳ ${code.slice(4)}, ${year}–${year + 1}`;
}

export function describeHours(hours: number | null): string {
  return hours === null ? notConfigured : `${formatNumber(hours)} giờ`;
}

export function formatDay(day: string): string {
  return day.split('-').reverse().join('/');
}

/** The latest semester that has started, or the first one when none has. */
export function currentSemester(semesters: readonly Semester[], today: string): Semester | undefined {
  const byStart = [...semesters].sort((a, b) => a.startsOn.localeCompare(b.startsOn));
  return byStart.filter(semester => semester.startsOn <= today).at(-1) ?? byStart[0];
}

export function todayText(): string {
  return new Date().toLocaleDateString('sv-SE');
}
