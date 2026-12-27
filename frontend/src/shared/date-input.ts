/** Puts the slashes in while a person types. Dots, dashes and a missing zero are fine too. */
export function shapeTypedDay(text: string): string {
  const parts = text.replace(/[.\s-]/g, '/').replace(/[^\d/]/g, '').split('/').slice(0, 3);
  for (const index of [0, 1]) {
    const part = parts[index] ?? '';
    if (part.length > 2) {
      parts[index] = part.slice(0, 2);
      parts[index + 1] = part.slice(2) + (parts[index + 1] ?? '');
    }
  }
  if (parts[2]) parts[2] = parts[2].slice(0, 4);
  return parts.join('/');
}

const completeDayPattern = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/;

/** Reads a day written as day/month/year. Returns `yyyy-mm-dd`, or nothing while it is not a real day. */
export function readTypedDay(text: string): string {
  const match = completeDayPattern.exec(text.trim());
  if (!match) return '';
  const day = `${match[3]}-${match[2].padStart(2, '0')}-${match[1].padStart(2, '0')}`;
  const date = new Date(`${day}T00:00:00Z`);
  return !Number.isNaN(date.getTime()) && date.toISOString().startsWith(day) ? day : '';
}

/** Explains why a non-empty typed day is not accepted, distinguishing calendar mistakes from incomplete input. */
export function findTypedDayProblem(text: string): string {
  const trimmed = text.trim();
  if (trimmed === '' || readTypedDay(trimmed) !== '') return '';
  return completeDayPattern.test(trimmed)
    ? 'Ngày này không có trong lịch.'
    : 'Hãy nhập đủ ngày/tháng/năm, ví dụ 02/01/2027.';
}
