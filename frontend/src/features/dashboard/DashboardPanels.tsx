import type { CSSProperties, ReactNode } from 'react';
import { Icon } from '../../shared/Icons';
import { StatCards } from '../../shared/StatCards';
import type { StatItem } from '../../shared/StatCards';
import { StatusBadge } from '../../shared/StatusBadge';
import type { AcademicMetrics, EarlyWarning, OperationsMetrics, PendingApproval, Progress, WarningKind, WorkloadRow } from './dashboard-api';
import { dateText, dateTimeText, numberText, percent, percentText, progressText, rateText, warningLabels } from './dashboard-format';

export function EmptyState({ title, children }: { title: string; children: ReactNode }) {
  return <div className="dash-empty"><strong>{title}</strong><p>{children}</p></div>;
}

export function AcademicKpis({ metrics }: { metrics: AcademicMetrics }) {
  const items: StatItem[] = [];
  const { teachingHours, indexedPublications, onTimeGraduation, studentWarning } = metrics;
  if (teachingHours) items.push({ label: 'Giờ giảng hoàn thành', icon: 'clock', tone: 'info', value: numberText(teachingHours.completed), unit: 'giờ', detail: `${percentText(teachingHours.completed, teachingHours.target)} định mức · Mục tiêu ${numberText(teachingHours.target)} giờ` });
  if (indexedPublications) items.push({ label: 'Công bố ISI/Scopus', icon: 'file', tone: 'research', value: numberText(indexedPublications.completed), unit: 'bài', detail: `${percentText(indexedPublications.completed, indexedPublications.target)} chỉ tiêu · Mục tiêu ${numberText(indexedPublications.target)} bài` });
  if (onTimeGraduation) items.push({ label: 'Tốt nghiệp đúng hạn', icon: 'graduation', tone: 'success', value: percentText(onTimeGraduation.count, onTimeGraduation.total), detail: `${rateText(onTimeGraduation)} sinh viên` });
  if (studentWarning) items.push({ label: 'Cảnh báo học vụ', icon: 'alert', tone: 'warning', value: percentText(studentWarning.count, studentWarning.total), detail: `${rateText(studentWarning)} sinh viên` });
  return items.length ? <StatCards title="Chỉ số hoạt động" items={items} />
    : <section className="dash-panel" aria-label="Chỉ số hoạt động"><EmptyState title="Chưa có số liệu cho kỳ này">Các chỉ số sẽ xuất hiện khi có dữ liệu nghiệp vụ trong phạm vi đã chọn.</EmptyState></section>;
}

export function OperationsKpis({ metrics }: { metrics: OperationsMetrics }) {
  const labels = { operational: 'Hoạt động', degraded: 'Gián đoạn', offline: 'Ngoại tuyến' };
  const apiTone = metrics.apiStatus === 'operational' ? 'success' : metrics.apiStatus === 'degraded' ? 'warning' : 'danger';
  const items: StatItem[] = [
    { label: 'Dịch vụ API', icon: 'shield', tone: apiTone, value: labels[metrics.apiStatus], detail: 'Tình trạng kết nối' },
    ...(metrics.reportJobsPending === undefined ? [] : [{ label: 'Báo cáo đang xử lý', icon: 'file', tone: metrics.reportJobsPending > 0 ? 'info' as const : 'success' as const, value: numberText(metrics.reportJobsPending), detail: 'Yêu cầu trong hàng đợi' }]),
    ...(metrics.reportJobsFailed === undefined ? [] : [{ label: 'Báo cáo bị lỗi', icon: 'alert', tone: metrics.reportJobsFailed > 0 ? 'danger' as const : 'success' as const, value: numberText(metrics.reportJobsFailed), detail: 'Yêu cầu cần kiểm tra' }]),
    { label: 'Đồng bộ gần nhất', icon: 'refresh', tone: metrics.lastSyncAt ? 'info' : 'warning', value: metrics.lastSyncAt ? dateText(metrics.lastSyncAt) : '—', detail: metrics.lastSyncAt ? dateTimeText(metrics.lastSyncAt) : 'Chưa ghi nhận' },
  ];
  return <StatCards title="Trạng thái hệ thống" items={items} />;
}

function WorkloadBar({ progress, label, variant, scale }: { progress: Progress; label: string; variant: 'teaching' | 'research'; scale: number }) {
  const ratio = percent(progress.completed, progress.target);
  return <div className={`dash-bar-row ${variant}`}>
    <span className="dash-sr-only">{label}</span>
    <span className="dash-bar-track" aria-hidden="true" style={{ '--target-marker': `${10000 / scale}%` } as CSSProperties}>
      <span className={`dash-bar ${variant}`} style={{ width: ratio === null ? 0 : `${Math.min(100, Math.max(0, (100 * ratio) / scale))}%` }} />
    </span>
    <span className="dash-bar-numbers"><strong>{percentText(progress.completed, progress.target)}</strong><small>{progressText(progress)} giờ</small></span>
  </div>;
}

export function WorkloadPanel({ rows, personal }: { rows: WorkloadRow[]; personal: boolean }) {
  const hasTeaching = rows.some(row => row.teachingHours);
  const hasResearch = rows.some(row => row.researchHours);
  const ratios = rows.flatMap(row => [row.teachingHours, row.researchHours].flatMap(item => item ? [percent(item.completed, item.target) ?? 0] : []));
  const scale = Math.max(100, Math.ceil(Math.max(0, ...ratios) / 50) * 50);
  return <section className="dash-panel dash-workload" aria-labelledby="workload-title">
    <div className="dash-panel-header"><div><h2 id="workload-title">{personal ? 'Khối lượng công việc cá nhân' : 'Khối lượng theo bộ môn'}</h2><p>Tỷ lệ giờ thực hiện so với định mức</p></div></div>
    {rows.length ? <>
      <div className="dash-chart-legend">
        {hasTeaching && <span><i className="dash-key teaching" />Giảng dạy</span>}
        {hasResearch && <span><i className="dash-key research" />Nghiên cứu</span>}
        <span><i className="dash-target-key" />Định mức 100%</span>
      </div>
      <div className="dash-chart">
        {rows.map(row => <div className="dash-chart-group" key={row.id}>
          <h3>{row.name}</h3>
          {row.teachingHours && <WorkloadBar progress={row.teachingHours} label="Giảng dạy" variant="teaching" scale={scale} />}
          {row.researchHours && <WorkloadBar progress={row.researchHours} label="Nghiên cứu" variant="research" scale={scale} />}
        </div>)}
        <div className="dash-chart-axis" aria-hidden="true"><div>{[0, scale / 2, scale].map(value => <span key={value}>{value}%</span>)}</div></div>
      </div>
    </> : <EmptyState title="Chưa có số liệu giờ">Chọn một học kỳ khác để xem khối lượng công việc.</EmptyState>}
  </section>;
}

export type WarningFilters = { kind: WarningKind | 'all'; severity: EarlyWarning['severity'] | 'all' };

export function WarningPanel({ warnings, filters, onChangeFilters, onSelect, onShowAll }: {
  warnings: EarlyWarning[]; filters?: WarningFilters; onChangeFilters?: (filters: WarningFilters) => void;
  onSelect: (warning: EarlyWarning) => void; onShowAll?: () => void;
}) {
  const compact = !filters;
  const alertPanel = compact && warnings.length > 0;
  const { kind, severity } = filters ?? { kind: 'all', severity: 'all' };
  const filtered = warnings.filter(item => (kind === 'all' || item.kind === kind) && (severity === 'all' || item.severity === severity));
  const visible = compact ? filtered.slice(0, 4) : filtered;
  return <section className={`dash-panel dash-warning-panel${alertPanel ? ' has-warnings' : ''}`} aria-label="Cảnh báo sớm">
    {compact ? <div className="dash-panel-header">
      <div><h2>Cảnh báo sớm <span className="dash-count">{warnings.length}</span></h2><p>Các trường hợp cần theo dõi</p></div>
    </div> : <div className="dash-list-filters">
      <label>Loại cảnh báo<select value={kind} onChange={event => onChangeFilters?.({ kind: event.target.value as WarningFilters['kind'], severity })}>
        <option value="all">Tất cả loại</option>
        {Object.entries(warningLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
      </select></label>
      <label>Mức độ<select value={severity} onChange={event => onChangeFilters?.({ kind, severity: event.target.value as WarningFilters['severity'] })}>
        <option value="all">Tất cả mức độ</option><option value="urgent">Ưu tiên cao</option><option value="attention">Cần theo dõi</option>
      </select></label>
      <span className="dash-list-count" role="status">{filtered.length} cảnh báo</span>
    </div>}
    {visible.length ? <ul className="dash-warning-list">
      {visible.map(item => <li key={item.id}>
        <button type="button" onClick={() => onSelect(item)}>
          <span className={`dash-warning-icon ${item.severity}`}><Icon name={item.severity === 'urgent' ? 'alert' : 'clock'} size={17} /></span>
          <span className="dash-warning-copy"><strong>{item.title}</strong><span>{item.subject}</span></span>
          <span className="dash-warning-value">
            <strong>{item.current}</strong>
            {compact ? <span>{item.severity === 'urgent' ? 'Ưu tiên cao' : 'Cần theo dõi'}</span>
              : <StatusBadge tone={item.severity === 'urgent' ? 'danger' : 'warning'}>{item.severity === 'urgent' ? 'Ưu tiên cao' : 'Cần theo dõi'}</StatusBadge>}
          </span>
          <Icon name="chevron" size={15} />
        </button>
      </li>)}
    </ul> : <EmptyState title="Không có cảnh báo">{filtered.length === warnings.length ? 'Chưa có cảnh báo trong phạm vi và kỳ đã chọn.' : 'Thử chọn loại cảnh báo hoặc mức độ khác.'}</EmptyState>}
    {compact && warnings.length > 0 && <div className="dash-panel-footer"><button className="dash-text-action" type="button" onClick={onShowAll}>Xem tất cả cảnh báo <Icon name="arrow" size={16} /></button></div>}
  </section>;
}

export function ApprovalPanel({ approvals, compact, onSelect, onShowAll }: {
  approvals: PendingApproval[]; compact?: boolean; onSelect: (approval: PendingApproval) => void; onShowAll?: () => void;
}) {
  const visible = compact ? approvals.slice(0, 4) : approvals;
  return <section className="dash-panel" aria-label="Hồ sơ chờ duyệt">
    {compact && <div className="dash-panel-header">
      <div><h2>Hồ sơ chờ duyệt <span className="dash-count">{approvals.length}</span></h2><p>Danh sách hồ sơ đang chờ Ban Chủ nhiệm Khoa xử lý</p></div>
      {!!visible.length && <button className="dash-text-action" type="button" onClick={onShowAll}>Xem danh sách <Icon name="arrow" size={16} /></button>}
    </div>}
    {visible.length ? <div className="dash-table-scroll" tabIndex={0} role="region" aria-label="Bảng hồ sơ chờ duyệt">
      <table className="dash-table dash-approval-table">
        <thead><tr>
          <th scope="col">Mã hồ sơ</th>
          <th scope="col">Hồ sơ</th>
          <th scope="col">Người gửi</th>
          <th scope="col">Ngày gửi</th>
          <th scope="col" className="dash-num">Thời gian chờ</th>
          <th scope="col">Thao tác</th>
        </tr></thead>
        <tbody>{visible.map(item => <tr key={item.id}>
          <td className="dash-code">{item.id}</td>
          <th scope="row"><strong>{item.title}</strong><small>{item.category}</small>
            <small className="dash-approval-mobile"><span className="dash-code">{item.id}</span> · {item.submittedBy} · {dateText(item.submittedAt)}<br />{item.durationHours > 48 ? <StatusBadge tone="danger">{numberText(item.durationHours)} giờ · Quá hạn</StatusBadge> : `${numberText(item.durationHours)} giờ chờ`}</small>
          </th>
          <td>{item.submittedBy}</td>
          <td className="dash-date">{dateText(item.submittedAt)}</td>
          <td className="dash-num">{item.durationHours > 48 ? <StatusBadge tone="danger">{numberText(item.durationHours)} giờ · Quá hạn</StatusBadge> : `${numberText(item.durationHours)} giờ`}</td>
          <td><button type="button" className="dash-button dash-row-action" aria-label={`Xem hồ sơ ${item.id}: ${item.title}`} onClick={() => onSelect(item)}>Xem hồ sơ</button></td>
        </tr>)}</tbody>
      </table>
    </div> : <EmptyState title="Không có hồ sơ chờ duyệt">Các hồ sơ cần xử lý trong kỳ đã chọn sẽ xuất hiện tại đây.</EmptyState>}
  </section>;
}
