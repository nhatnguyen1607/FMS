import { formatNumber } from '../../../shared/format-number';
import { schoolDataLabels } from '../../../shared/school-data-words';

export type Delivery = {
  id: string;
  at: string;
  person: string | null;
  received: Record<string, number> | null;
  problems: string[];
  problemCount: number;
};
export type DeliveryPage = { items: Delivery[]; missingPeople: number; waitingLecturers: number };

/** Every kind of data that came, always in the same order. The history keeps them in no order. */
export function listReceived(received: Record<string, number>): { label: string; count: number }[] {
  return Object.keys(schoolDataLabels).filter(kind => received[kind] > 0)
    .map(kind => ({ label: schoolDataLabels[kind], count: received[kind] }));
}

export function describeDelivery({ received, problemCount }: Delivery): string {
  if (!received) return `Chưa lưu dòng nào vì có ${formatNumber(problemCount)} lỗi`;
  const rows = Object.values(received).reduce((sum, count) => sum + count, 0);
  return `Đã nhận ${formatNumber(rows)} dòng`;
}

export function describeGrantedLecturers(granted: number): string {
  if (granted === 0) return 'Không có người nào được cấp thêm vai trò Giảng viên.';
  return `Đã cấp vai trò Giảng viên cho ${formatNumber(granted)} người.`;
}
