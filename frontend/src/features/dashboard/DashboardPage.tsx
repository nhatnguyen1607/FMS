import { useEffect, useRef, useState } from 'react';
import type { ReactNode, RefObject } from 'react';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import type { Role } from '../../shared/roles';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { AcademicKpis, ApprovalPanel, OperationsKpis, WarningPanel, WorkloadPanel } from './DashboardPanels';
import type { WarningFilters } from './DashboardPanels';
import { DashboardReports } from './DashboardReports';
import type { DashboardFilters, DashboardGateway, DashboardSummary, EarlyWarning, PendingApproval, Semester, WorkloadRow } from './dashboard-api';
import { dateTimeText, numberText, semesterLabels, warningLabels } from './dashboard-format';
import './dashboard.css';

const sections = {
  overview: { label: 'Tổng quan', icon: 'dashboard' },
  warnings: { label: 'Cảnh báo sớm', icon: 'bell' },
  approvals: { label: 'Hồ sơ chờ duyệt', icon: 'approvals' },
  reports: { label: 'Báo cáo', icon: 'file' },
} as const;
type Section = keyof typeof sections;
type Selection = { kind: 'warning'; item: EarlyWarning } | { kind: 'approval'; item: PendingApproval };
type Snapshot = { summary: DashboardSummary; workload: WorkloadRow[]; warnings: EarlyWarning[]; approvals: PendingApproval[] };
type LoadResult = { filters: DashboardFilters | null; revision: number } & ({ data: Snapshot } | { error: string });

async function readDashboard(gateway: DashboardGateway, filters: DashboardFilters | null, signal: AbortSignal): Promise<Snapshot> {
  const summary = await gateway.getSummary(filters, signal);
  if (summary.kind === 'operations') return { summary, workload: [], warnings: [], approvals: [] };
  const [workload, warnings, approvals] = await Promise.all([
    gateway.getWorkload(summary.filters, signal),
    gateway.getWarnings(summary.filters, signal),
    summary.permissions.viewApprovals ? gateway.getApprovals(summary.filters, signal) : [],
  ]);
  return { summary, workload, warnings, approvals };
}

function DetailsDialog({ selection, summary, approve, onClose }: {
  selection: Selection; summary: DashboardSummary; approve?: (id: string) => Promise<void>; onClose: (approved: boolean) => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const approved = useRef(false);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  useEffect(() => { if (!ref.current?.open) ref.current?.showModal(); }, []);

  const department = summary.departments.find(item => item.id === selection.item.departmentId)?.name;
  const item = selection.item;
  const warning = selection.kind === 'warning' ? selection.item : null;
  const approval = selection.kind === 'approval' ? selection.item : null;

  async function confirm() {
    if (!approval || !approve) return;
    setBusy(true);
    setError('');
    try {
      await approve(approval.id);
      approved.current = true;
      ref.current?.close();
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể duyệt hồ sơ mẫu. Vui lòng thử lại.');
    } finally {
      setBusy(false);
    }
  }

  return <dialog ref={ref} className="dash-dialog" aria-labelledby="detail-title" onClose={() => onClose(approved.current)} onCancel={event => { if (busy) event.preventDefault(); }}>
    <div className="dash-dialog-head"><h2 id="detail-title">{item.title}</h2><button type="button" className="dash-icon-button" aria-label="Đóng chi tiết" autoFocus onClick={() => ref.current?.close()} disabled={busy}><Icon name="close" size={20} /></button></div>
    <div className="dash-dialog-body">
      <p>{item.description}</p>
      <dl className="dash-details">
        {department && <div><dt>Bộ môn</dt><dd>{department}</dd></div>}
        {warning && <>
          <div><dt>Đối tượng</dt><dd>{warning.subject}</dd></div>
          <div><dt>Loại cảnh báo</dt><dd>{warningLabels[warning.kind]}</dd></div>
          <div><dt>Mức độ</dt><dd>{warning.severity === 'urgent' ? 'Ưu tiên cao' : 'Cần theo dõi'}</dd></div>
          <div><dt>Giá trị ghi nhận</dt><dd>{warning.current}</dd></div>
          <div><dt>Ngưỡng cảnh báo</dt><dd>{warning.threshold}</dd></div>
          <div><dt>Thời điểm ghi nhận</dt><dd>{dateTimeText(warning.occurredAt)}</dd></div>
        </>}
        {approval && <>
          <div><dt>Mã hồ sơ</dt><dd>{approval.id}</dd></div>
          <div><dt>Loại hồ sơ</dt><dd>{approval.category}</dd></div>
          <div><dt>Người gửi</dt><dd>{approval.submittedBy}</dd></div>
          <div><dt>Thời điểm gửi</dt><dd>{dateTimeText(approval.submittedAt)}</dd></div>
          <div><dt>Thời gian chờ</dt><dd>{numberText(approval.durationHours)} giờ</dd></div>
        </>}
      </dl>
      {import.meta.env.DEV && confirming && <p className="dash-confirm" role="status">Duyệt hồ sơ mẫu sẽ cập nhật danh sách chờ và cảnh báo liên quan trong phiên xem trước.</p>}
      {error && <p className="dash-error-text" role="alert">{error}</p>}
    </div>
    <div className="dash-dialog-actions">
      <button type="button" className="dash-button" disabled={busy} onClick={() => confirming ? setConfirming(false) : ref.current?.close()}>{confirming ? 'Hủy' : 'Đóng'}</button>
      {import.meta.env.DEV && approval && approve && <button type="button" className="dash-button dash-approve" disabled={busy} onClick={() => confirming ? void confirm() : setConfirming(true)}>
        {confirming ? (busy ? 'Đang cập nhật…' : 'Xác nhận duyệt mẫu') : 'Duyệt mô phỏng'}
      </button>}
    </div>
  </dialog>;
}

export function DashboardPage({ gateway, userName, role, preview = false, onChangeRole, roleControlRef, onExit, exitDisabled, sessionError, accountControls, onManage }: {
  gateway: DashboardGateway;
  userName: string;
  role?: Role;
  preview?: boolean;
  onChangeRole?: (role: Role) => void;
  roleControlRef?: RefObject<HTMLSelectElement | null>;
  onExit: () => void;
  exitDisabled?: boolean;
  sessionError?: string;
  accountControls?: ReactNode;
  onManage?: () => void;
}) {
  const [section, setSection] = useState<Section>('overview');
  const [filters, setFilters] = useState<DashboardFilters | null>(null);
  const [revision, setRevision] = useState(0);
  const [loaded, setLoaded] = useState<LoadResult | null>(null);
  const [lastView, setLastView] = useState<DashboardSummary | null>(null);
  const [warningFilters, setWarningFilters] = useState<WarningFilters>({ kind: 'all', severity: 'all' });
  const [selection, setSelection] = useState<Selection | null>(null);
  const [message, setMessage] = useState('');
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    const controller = new AbortController();
    readDashboard(gateway, filters, controller.signal).then(data => {
      if (controller.signal.aborted) return;
      setLoaded({ data, filters, revision });
      setLastView(data.summary);
    }).catch((reason: unknown) => {
      if (controller.signal.aborted) return;
      const error = reason instanceof Error ? reason.message : 'Không thể tải bảng điều hành. Vui lòng thử lại.';
      setLoaded({ error, filters, revision });
    });
    return () => controller.abort();
  }, [gateway, filters, revision]);

  const result = loaded?.filters === filters && loaded.revision === revision ? loaded : null;
  const view = result && 'data' in result ? result.data : null;
  const summary = view?.summary ?? lastView;
  const activeRole = summary?.scope.role ?? role;
  const operations = summary?.kind === 'operations' || (!summary && activeRole === 'Admin');
  const visibleSections: Section[] = operations ? ['overview'] : ['overview', 'warnings'];
  if (!operations && summary?.permissions.viewApprovals) visibleSections.push('approvals');
  if (!operations && summary?.permissions.exportReports) visibleSections.push('reports');
  const currentSection = visibleSections.includes(section) ? section : 'overview';
  const effectiveFilters = filters ?? summary?.filters;
  const isPreview = import.meta.env.DEV && preview;
  const canChangeRole = import.meta.env.DEV && onChangeRole;
  const canMockApprove = isPreview && activeRole === 'Dean' && summary?.permissions.viewApprovals && gateway.approvePreview;

  function refresh() { setRevision(value => value + 1); }

  function navigate(next: Section) {
    setSection(next);
    setMessage('');
    window.requestAnimationFrame(() => heading.current?.focus());
  }

  function updateFilters(next: Partial<DashboardFilters>) {
    if (!effectiveFilters) return;
    setMessage('');
    setFilters({ ...effectiveFilters, ...next });
  }

  async function approve(id: string) {
    if (!canMockApprove) return;
    await canMockApprove(id);
    setMessage(`Đã duyệt mô phỏng hồ sơ ${id}.`);
    refresh();
  }

  return <WorkspaceFrame navigationLabel="Điều hành" navigation={<>
        {visibleSections.map(key => <button key={key} type="button" aria-current={currentSection === key ? 'page' : undefined} onClick={() => navigate(key)}>
          <Icon name={sections[key].icon} size={19} /><span>{sections[key].label}</span>
        </button>)}
        {onManage && <button type="button" onClick={onManage}><Icon name="shield" size={19} /><span>Tài khoản và quyền</span></button>}
      </>} context={<>
        <WorkspaceBreadcrumb
          area="Bảng điều hành"
          current={currentSection === 'overview' ? (operations ? 'Vận hành hệ thống' : 'Tổng quan') : sections[currentSection].label}
        />
        {isPreview && <span className="dash-demo-label">Dữ liệu minh họa</span>}
      </>}
      onExit={onExit} exitDisabled={exitDisabled} exitLabel={canChangeRole ? 'Thoát bản xem trước' : undefined} account={<>
          {accountControls}
          {canChangeRole && activeRole && <label className="dash-role-select"><span>Vai trò mô phỏng</span>
            <select ref={roleControlRef} value={activeRole} onChange={event => canChangeRole(event.target.value as Role)}>
              {Object.entries(roleLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </label>}
          {!canChangeRole && <WorkspaceUser name={userName} role={activeRole ? roleLabels[activeRole] : undefined} />}
      </>}>

      <main id="main-content" className="dash-main" tabIndex={-1}>
        <div className="dash-page-heading">
          <div><h1 ref={heading} tabIndex={-1}>{currentSection === 'overview' ? (operations ? 'Vận hành hệ thống' : 'Bảng điều hành') : sections[currentSection].label}</h1>
            {summary && <p>{summary.scope.label}{(canChangeRole && summary.scope.kind !== 'personal') ? ` · ${userName}` : ''}</p>}
          </div>
          <button className="dash-button" type="button" onClick={refresh} disabled={!result}><Icon name="refresh" size={16} />Làm mới</button>
        </div>
        {sessionError && <p className="dash-load-error" role="alert">{sessionError}</p>}
        {!operations && summary && effectiveFilters && <div className="dash-filterbar" aria-label="Bộ lọc kỳ báo cáo">
          <label>Năm học<select value={effectiveFilters.academicYear} onChange={event => updateFilters({ academicYear: event.target.value })}>
            {summary.academicYears.map(year => <option key={year} value={year}>{year}</option>)}
          </select></label>
          <label>Học kỳ<select value={effectiveFilters.semester} onChange={event => updateFilters({ semester: event.target.value as Semester })}>
            {Object.entries(semesterLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select></label>
          {summary.departments.length > 1 && <label>Bộ môn<select value={effectiveFilters.departmentId ?? ''} onChange={event => updateFilters({ departmentId: event.target.value || undefined })}>
            <option value="">Tất cả bộ môn</option>{summary.departments.map(dept => <option key={dept.id} value={dept.id}>{dept.name}</option>)}
          </select></label>}
          {summary.updatedAt && <span className="dash-updated"><Icon name="clock" size={16} />Cập nhật {dateTimeText(summary.updatedAt)}</span>}
        </div>}
        {message && <div className="dash-success" role="status"><Icon name="check" size={18} />{message}</div>}
        {!result && <div className="dash-loading" role="status" aria-live="polite"><span className="dash-sr-only">Đang tải dữ liệu điều hành…</span><div /><div /></div>}
        {result && 'error' in result && <div className="dash-load-error" role="alert"><p>{result.error}</p><button className="dash-button" type="button" onClick={refresh}>Thử lại</button></div>}

        {view && currentSection === 'overview' && (view.summary.kind === 'operations'
          ? <OperationsKpis metrics={view.summary.metrics} />
          : <div className="dash-overview">
            <AcademicKpis metrics={view.summary.metrics} />
            <div className="dash-overview-grid">
              <WorkloadPanel rows={view.workload} personal={view.summary.scope.kind === 'personal'} />
              <WarningPanel warnings={view.warnings} onSelect={item => setSelection({ kind: 'warning', item })} onShowAll={() => navigate('warnings')} />
            </div>
            {view.summary.permissions.viewApprovals && <ApprovalPanel approvals={view.approvals} compact onSelect={item => setSelection({ kind: 'approval', item })} onShowAll={() => navigate('approvals')} />}
          </div>)}
        {view && currentSection === 'warnings' && <WarningPanel warnings={view.warnings} filters={warningFilters} onChangeFilters={setWarningFilters} onSelect={item => setSelection({ kind: 'warning', item })} />}
        {view && currentSection === 'approvals' && <ApprovalPanel approvals={view.approvals} onSelect={item => setSelection({ kind: 'approval', item })} />}
        {view && currentSection === 'reports' && <DashboardReports summary={view.summary} gateway={gateway} preview={isPreview} />}
      </main>
    {selection && summary && <DetailsDialog key={selection.item.id} selection={selection} summary={summary} approve={canMockApprove ? approve : undefined} onClose={approved => {
      setSelection(null);
      if (approved) window.requestAnimationFrame(() => heading.current?.focus());
    }} />}
  </WorkspaceFrame>;
}
