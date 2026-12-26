export const weekdays = [1, 2, 3, 4, 5, 6, 7];
export const periods = Array.from({ length: 20 }, (_, index) => index + 1);

export function weekdayName(weekday: number): string {
  return weekday === 7 ? 'Chủ nhật' : `Thứ ${weekday + 1}`;
}

export function describePeriods({ firstPeriod, lastPeriod }: { firstPeriod: number; lastPeriod: number }): string {
  return firstPeriod === lastPeriod ? `tiết ${firstPeriod}` : `tiết ${firstPeriod}–${lastPeriod}`;
}

function utcDay(day: string): Date {
  return new Date(`${day}T00:00:00Z`);
}

function isoDay(day: Date): string {
  return day.toISOString().slice(0, 10);
}

/** Monday is 1 and Sunday is 7, as in the timetable. */
export function weekdayOf(day: string): number {
  return utcDay(day).getUTCDay() || 7;
}

export function shiftDay(day: string, deltaDays: number): string {
  const date = utcDay(day);
  date.setUTCDate(date.getUTCDate() + deltaDays);
  return isoDay(date);
}

export function mondayOf(day: string): string {
  return shiftDay(day, -(weekdayOf(day) - 1));
}

export function weekDays(monday: string): string[] {
  return weekdays.map((_, index) => shiftDay(monday, index));
}

/** Room codes are typed by hand, so capitals and spaces make no other room. */
export function isSameRoom(one: string, other: string): boolean {
  const plain = (code: string) => code.replaceAll(' ', '').toLowerCase();
  return plain(one) === plain(other);
}
