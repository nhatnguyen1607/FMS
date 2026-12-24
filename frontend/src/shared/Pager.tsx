import { formatNumber } from './format-number';
import { countPages, pageRange } from './list-query';
import type { Page } from './list-query';

/** The range describes the rows on screen; the page number is the page the person asked for. */
export function Pager({ data, page, noun, onPageChange }: {
  data: Page<unknown>;
  page: number;
  noun: string;
  onPageChange: (page: number) => void;
}) {
  const pages = countPages(data.total);
  const { first, last } = pageRange(data.page, data.items.length);

  return <nav className="workspace-pager" aria-label={`Phân trang ${noun}`}>
    <span>{formatNumber(first)}–{formatNumber(last)} trong tổng số {formatNumber(data.total)} {noun}</span>
    <div className="workspace-inline">
      <button className="workspace-button" type="button" disabled={page <= 1} onClick={() => onPageChange(page - 1)}>Trước</button>
      <span className="workspace-pager-current" aria-live="polite">Trang {formatNumber(page)} / {formatNumber(pages)}</span>
      <button className="workspace-button" type="button" disabled={page >= pages} onClick={() => onPageChange(page + 1)}>Sau</button>
    </div>
  </nav>;
}
