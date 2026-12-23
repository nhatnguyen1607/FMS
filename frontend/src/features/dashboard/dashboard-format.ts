import type { Progress, Rate, Semester, WarningKind } from './dashboard-api';

const numbers = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 1 });
const dates = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' });
const times = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Asia/Ho_Chi_Minh' });

export const numberText = (value: number) => numbers.format(value);
export const dateText = (value: string) => dates.format(new Date(value));
export const dateTimeText = (value: string) => times.format(new Date(value));
export const percent = (value: number, total: number) => total ? (100 * value) / total : null;
export const percentText = (value: number, total: number) => {
  const ratio = percent(value, total);
  return ratio === null ? '—' : `${numberText(ratio)}%`;
};
export const progressText = ({ completed, target }: Progress) => `${numberText(completed)} / ${numberText(target)}`;
export const rateText = ({ count, total }: Rate) => `${numberText(count)} / ${numberText(total)}`;

export const semesterLabels: Record<Semester, string> = { 'all': 'Cả năm', '1': 'Học kỳ 1', '2': 'Học kỳ 2' };
export const warningLabels: Record<WarningKind, string> = {
  overQuota: 'Vượt định mức giảng dạy',
  highFailure: 'Tỷ lệ không đạt cao',
  signatureOverdue: 'Chờ ký quá hạn',
  thesisOverdue: 'Đồ án quá hạn',
  labUnavailable: 'Sự cố phòng Lab',
};
