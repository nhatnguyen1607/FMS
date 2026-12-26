export const weekdays = [1, 2, 3, 4, 5, 6, 7];

export function weekdayName(weekday: number): string {
  return weekday === 7 ? 'Chủ nhật' : `Thứ ${weekday + 1}`;
}

export function describePeriods({ firstPeriod, lastPeriod }: { firstPeriod: number; lastPeriod: number }): string {
  return firstPeriod === lastPeriod ? `tiết ${firstPeriod}` : `tiết ${firstPeriod}–${lastPeriod}`;
}
