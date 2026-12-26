import { useState } from 'react';
import { AppLink } from '../../shared/AppLink';
import { formatNumber } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { BlockErrors, findFailed, isStillLoading } from './block-state';
import { pendingSectionId } from './dashboard-address';
import { pendingSpecs } from './dashboard-sources';
import { emptyPendingText, formatWaitingDuration, overdueBadgeLabel } from './dashboard-words';
import { pendingRows, pendingTotal } from './pending-rows';
import type { DashboardData } from './use-dashboard-data';

const shownRows = 5;

export function PendingApprovalsBlock({ data, onOpen, onReviewRequest }: {
  data: DashboardData;
  onOpen: (href: string) => void;
  onReviewRequest: (requestId: string) => void;
}) {
  const [now] = useState(() => Date.now());
  const { blocks: { pending: kinds }, ctx, pending } = data;
  if (kinds.length === 0) return null;

  const sources = data.sourcesOf(kinds.map(kind => pending[kind]), kinds.includes('faculty-rules'));
  const failed = findFailed(sources);
  const loading = sources.some(isStillLoading);
  const rows = pendingRows(kinds, pending, shownRows);
  const waiting = kinds.map(kind => ({ kind, total: pendingTotal(kind, pending) })).filter(({ total }) => total > 0);
  const total = waiting.reduce((sum, kind) => sum + kind.total, 0);

  return <section id={pendingSectionId} tabIndex={-1} className="workspace-panel dashboard-block dashboard-pending" aria-label="Chờ bạn duyệt" aria-busy={loading}>
    <div className="workspace-panel-header">
      <h2>Chờ bạn duyệt</h2>
      {total > 0 && !loading && <span className="workspace-count">{formatNumber(total)}</span>}
    </div>
    <BlockErrors failed={failed} />
    {loading && <p className="workspace-loading" role="status">Đang tải dữ liệu…</p>}
    {!loading && rows.length === 0 && failed.length === 0 && <p className="workspace-empty">{emptyPendingText}</p>}
    {!loading && rows.length > 0 && <>
      <table className="workspace-table workspace-stack-table dashboard-pending-table">
        <thead><tr>
          <th scope="col">Nội dung</th><th scope="col">Loại</th><th scope="col">Người gửi</th><th scope="col">Đã chờ</th><th scope="col">Thao tác</th>
        </tr></thead>
        <tbody>{rows.map(row => <tr key={row.key}>
          <th scope="row">{row.title}</th>
          <td data-label="Loại">{pendingSpecs[row.kind].label}</td>
          <td data-label="Người gửi">{row.sender}</td>
          <td data-label="Đã chờ">
            <div className="badge-list">
              <span className="workspace-tabular">{formatWaitingDuration(row.waitingSince, now)}</span>
              {row.overdue && <StatusBadge tone="danger">{overdueBadgeLabel}</StatusBadge>}
            </div>
          </td>
          <td data-label="Thao tác">
            {row.kind === 'requests'
              ? <button type="button" className="workspace-button" onClick={() => onReviewRequest(row.id)}>Xem và duyệt</button>
              : <AppLink className="workspace-button" href={row.href} onFollow={() => onOpen(row.href)}>Xem và duyệt</AppLink>}
          </td>
        </tr>)}</tbody>
      </table>
      <p className="dashboard-pending-links">
        <span className="workspace-muted">Xem tất cả:</span>
        {waiting.map(({ kind, total: amount }) => {
          const href = pendingSpecs[kind].openListHref(ctx);
          return <AppLink key={kind} className="record-link" href={href} onFollow={() => onOpen(href)}>{pendingSpecs[kind].label} ({formatNumber(amount)})</AppLink>;
        })}
      </p>
    </>}
  </section>;
}
