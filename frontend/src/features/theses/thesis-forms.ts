import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { isTime } from '../../shared/time-input';
import type { CouncilRole } from './theses-api';

/** Reads a number of at most two decimals between 0 and the largest value. A comma works like a point. Null when it is not one. */
export function readDecimal(text: string, largest: number): number | null {
  if (!/^\d{1,3}([.,]\d{1,2})?$/.test(text.trim())) return null;
  const value = Number(text.trim().replace(',', '.'));
  return value <= largest ? value : null;
}

export function decimalText(value: number | null): string {
  return value === null ? '' : String(value).replace('.', ',');
}

/** The problem of each of the four milestones by its position. */
export function checkDates(dates: readonly string[]): Problems {
  return listProblems(Object.fromEntries(dates.map((date, index) => [index,
    date === '' ? 'Hãy nhập hạn của mốc này.' : index > 0 && date < dates[index - 1] && 'Hạn của mốc sau không được sớm hơn mốc trước.'])));
}

export const emptyDates: readonly string[] = ['', '', '', ''];

export type MemberRow = { lecturerId: string; role: CouncilRole };

export function checkMembers(members: readonly MemberRow[]): string {
  if (members.some(({ lecturerId }) => lecturerId === '')) return 'Hãy chọn giảng viên cho từng thành viên hoặc bỏ dòng trống.';
  if (new Set(members.map(({ lecturerId }) => lecturerId)).size !== members.length) return 'Mỗi giảng viên chỉ có một vai trò trong hội đồng.';
  const has = (role: CouncilRole) => members.filter(member => member.role === role).length > 1;
  return has('CHAIR') || has('SECRETARY') ? 'Hội đồng chỉ có một chủ tịch và một thư ký.' : '';
}

export type CouncilDraft = { name: string; day: string; time: string; members: readonly MemberRow[] };

/** The defence may be planned later, but a day needs its time and the other way round. */
export function checkCouncil({ name, day, time, members }: CouncilDraft): Problems<'name' | 'day' | 'time' | 'members'> {
  const oneMissing = 'Hãy nhập cả ngày và giờ bảo vệ, hoặc để trống cả hai.';
  return listProblems({
    name: name.trim().length < 2 && 'Hãy nhập tên hội đồng.',
    day: !day && time !== '' && oneMissing,
    time: time === '' ? day !== '' && oneMissing : !isTime(time) && 'Hãy nhập giờ từ 00:00 đến 23:59, ví dụ 08:30.',
    members: checkMembers(members),
  });
}

/** The value of a date and time field for a moment, in the time of this computer. */
export function dateTimeValue(time: string | null): string {
  return time === null ? '' : new Date(time).toLocaleString('sv-SE').slice(0, 16).replace(' ', 'T');
}

/** The version travels in the form, because the body is the file. */
export function draftBody(file: File, version: string): FormData {
  const form = new FormData();
  form.append('file', file);
  form.append('version', version);
  return form;
}
