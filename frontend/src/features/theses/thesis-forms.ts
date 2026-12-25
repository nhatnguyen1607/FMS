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

/** What is wrong with the dates of the four milestones, or an empty text. */
export function checkDates(dates: readonly string[]): string {
  if (dates.some(date => date === '')) return 'Hãy nhập đủ hạn của bốn mốc.';
  return dates.some((date, index) => index > 0 && date < dates[index - 1]) ? 'Hạn của mốc sau không được sớm hơn mốc trước.' : '';
}

export const emptyDates: readonly string[] = ['', '', '', ''];

const largestFile = 20 * 1024 * 1024;

/** The server looks at the content too. This only saves waiting for an upload that is refused. */
export function checkDraftFile(file: Pick<File, 'name' | 'size'> | null): string {
  if (!file) return 'Hãy chọn một tệp PDF.';
  if (!file.name.toLowerCase().endsWith('.pdf')) return 'Bản thảo phải là tệp PDF.';
  return file.size > largestFile ? 'Tệp lớn hơn 20 MB. Hãy giảm dung lượng rồi chọn lại.' : '';
}

export type MemberRow = { lecturerId: string; role: CouncilRole };

export function checkCouncil(name: string, members: readonly MemberRow[]): string {
  if (name.trim().length < 2) return 'Hãy nhập tên hội đồng.';
  if (members.some(({ lecturerId }) => lecturerId === '')) return 'Hãy chọn giảng viên cho từng thành viên hoặc bỏ dòng trống.';
  if (new Set(members.map(({ lecturerId }) => lecturerId)).size !== members.length) return 'Mỗi giảng viên chỉ có một vai trò trong hội đồng.';
  const has = (role: CouncilRole) => members.filter(member => member.role === role).length > 1;
  return has('CHAIR') || has('SECRETARY') ? 'Hội đồng chỉ có một chủ tịch và một thư ký.' : '';
}

/** The value of a date and time field for a moment, in the time of this computer. */
export function dateTimeValue(time: string | null): string {
  return time === null ? '' : new Date(time).toLocaleString('sv-SE').slice(0, 16).replace(' ', 'T');
}
