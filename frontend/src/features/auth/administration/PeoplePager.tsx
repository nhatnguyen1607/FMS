import { formatNumber } from '../../../shared/format-number';
import type { AccountPage } from './administration-api';
import { countPages, pageRange } from './people-query';

/** The range describes the rows on screen; the page number is the page the person asked for. */
export function PeoplePager({ data, page, onPageChange }: { data: AccountPage; page: number; onPageChange: (page: number) => void }) {
  const pages = countPages(data.total);
  const { first, last } = pageRange(data.page, data.items.length);

  return <nav className="admin-pager" aria-label="Phân trang người dùng">
    <span>{formatNumber(first)}–{formatNumber(last)} trong tổng số {formatNumber(data.total)} người dùng</span>
    <div className="admin-inline">
      <button className="workspace-button" type="button" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>Trước</button>
      <span className="admin-pager-current" aria-live="polite">Trang {formatNumber(page)} / {formatNumber(pages)}</span>
      <button className="workspace-button" type="button" disabled={page >= pages} onClick={() => onPageChange(page + 1)}>Sau</button>
    </div>
  </nav>;
}
