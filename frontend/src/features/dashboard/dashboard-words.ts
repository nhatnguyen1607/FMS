import { formatNumber } from '../../shared/format-number';
import { roleLabels } from '../../shared/roles';
import { formatTime } from '../../shared/semesters';
import type { Assignment } from '../../shared/session';
import type { DashboardDelivery } from './dashboard-sources';

export const dashboardHeading = 'Tổng quan';
export const overdueBadgeLabel = 'Quá 48 giờ';
export const emptyAlertsText = 'Không có việc nào cần xử lý.';
export const emptyPendingText = 'Hiện không có hồ sơ nào chờ bạn duyệt.';
export const rulesLinkLabel = 'Hệ số và định mức';
export const targetOwnerNote = `${roleLabels.Secretary} nhập, ${roleLabels.Dean} duyệt`;
export const noSemestersText = 'Chưa nhận được năm học và học kỳ từ Phòng Đào tạo.';
export const hoursOwnerNote = `Định mức do Phòng Tổ chức gửi; hệ số do ${roleLabels.Secretary} nhập, ${roleLabels.Dean} duyệt`;

export const hoursNotReady = 'Chưa tính được phần trăm giờ của Bộ môn nào vì còn thiếu định mức hoặc hệ số.';

export const graduationRateNote = {
  label: 'Tỷ lệ sinh viên tốt nghiệp đúng hạn',
  value: 'Chưa có dữ liệu',
  detail: 'thiếu thời gian đào tạo chuẩn của từng chương trình do Phòng Đào tạo cung cấp',
} as const;

export function dashboardSubtitle(active: Assignment): string {
  const place = active.departmentName ?? active.facultyName ?? 'Toàn trường';
  return `${roleLabels[active.role]} · ${place}`;
}

export function formatWaitingDuration(since: string | null, nowMs: number): string {
  if (!since) return '—';
  const started = Date.parse(since);
  if (Number.isNaN(started)) return '—';
  const minutes = Math.max(0, Math.floor((nowMs - started) / 60000));
  if (minutes < 1) return 'Vừa gửi';
  if (minutes < 60) return `${formatNumber(minutes)} phút`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${formatNumber(hours)} giờ`;
  return `${formatNumber(Math.floor(hours / 24))} ngày`;
}

export function summarizeNames(names: readonly string[], total: number): string {
  const shown = names.map(name => name.trim()).filter(name => name !== '').slice(0, 2);
  if (shown.length === 0) return '';
  const remaining = total - shown.length;
  return remaining > 0 ? `${shown.join(', ')} và ${formatNumber(remaining)} mục khác` : shown.join(', ');
}

export function describeSchoolDataLoad(items: readonly DashboardDelivery[]): { value: string; detail: string; tone: 'info' | 'danger' } {
  const last = items[0];
  if (!last) {
    return { value: 'Chưa nạp', detail: 'Chưa có lần nạp dữ liệu nào từ các phòng', tone: 'info' };
  }
  const time = formatTime(last.at);
  if (!last.received) {
    return {
      value: 'Bị từ chối',
      detail: `${time} · Có ${formatNumber(last.problemCount)} lỗi, chưa lưu dòng nào`,
      tone: 'danger',
    };
  }
  const rows = Object.values(last.received).reduce((sum, count) => sum + count, 0);
  const actor = last.person ?? 'Khi FMS khởi động';
  return {
    value: 'Đã nạp',
    detail: `${time} · ${formatNumber(rows)} dòng · ${actor}`,
    tone: 'info',
  };
}
