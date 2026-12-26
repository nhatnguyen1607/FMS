import { nameWithCode } from '../../shared/names';
import type { Clash, SchoolChange } from './teaching-api';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { describePeriods, weekdayName } from '../../shared/timetable';

export function describeClash({ classCode, courseName, room, ...session }: Clash): string {
  return `Lớp ${nameWithCode(courseName, classCode)}, phòng ${room}, ${weekdayName(session.weekday)}, ${describePeriods(session)}`;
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
