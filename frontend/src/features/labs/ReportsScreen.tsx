import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canHandleReports, canManageRooms } from './labs-access';
import { reportStatuses } from './labs-api';
import type { NamedRef, ReportCounts, ReportItem, ReportPage, ReportStatus } from './labs-api';
import { emptyReportsQuery, reportsPath } from './labs-query';
import type { ReportStatusFilter, ReportsQuery } from './labs-query';
import { EquipmentConditionBadge, ReportStatusBadge, RoomLink } from './LabsParts';
import type { OpenView } from './LabsParts';
import { ReportHandleDialog } from './ReportHandleDialog';

const noun = 'phiếu báo hỏng';
const stations: readonly [ReportStatus, keyof ReportCounts][] = [
  ['NEW', 'new'],
  ['IN_PROGRESS', 'inProgress'],
  ['DONE', 'done'],
];

export function ReportsScreen({ reportId, active, query, onQueryChange, onOpen }: {
  reportId: string | null;
  active: Assignment;
  query: ReportsQuery;
  onQueryChange: Dispatch<SetStateAction<ReportsQuery>>;
  onOpen: OpenView;
}) {
  const isAdmin = canManageRooms(active);
  const reports = useServerData<ReportPage>(reportsPath(query, reportId));
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const action = useAction();
  const [handling, setHandling] = useState<{ mode: 'start' | 'finish'; report: ReportItem } | null>(null);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ReportsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(reports, reportId === null ? query.page : 1, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyReportsQuery);
  }

  function finishHandling() {
    setHandling(null);
    reports.reload();
  }

  const filtered = hasActiveFilters(query);
  const showActions = canHandleReports(active) || (reports.data?.items.some(item => item.actions.canStart || item.actions.canFinish) ?? false);
  const busy = action.busy || reports.loading || reports.error !== '';

  return <>
    <ScreenMessages action={action} sources={[faculties, reports]} />
    {reportId === null && <>
      {reports.data && <StatusStrip
        label="Số phiếu báo hỏng theo trạng thái"
        stations={stations.map(([status, key]) => ({
          key: status,
          label: reportStatuses[status].label,
          amount: reports.data!.counts[key],
          pressed: query.status === status,
          onChoose: () => change({ status: query.status === status ? '' : status }),
        }))}
        alerts={[{
          key: 'OPEN',
          icon: 'alert',
          tone: 'warning',
          label: 'Chưa xong',
          amount: reports.data.counts.new + reports.data.counts.inProgress,
          pressed: query.status === 'OPEN',
          onChoose: () => change({ status: query.status === 'OPEN' ? '' : 'OPEN' }),
        }]} />}
      <FilterBar label="Bộ lọc phiếu báo hỏng" total={reports.data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm phiếu" placeholder="Thiết bị, phòng, mô tả hoặc người báo" value={searchText} onChange={setSearchText} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId })} />}
        <label>Trạng thái
          <select value={query.status} onChange={event => change({ status: event.target.value as ReportStatusFilter })}>
            <option value="">Tất cả trạng thái</option>
            <option value="OPEN">Chưa xong</option>
            {stations.map(([status]) => <option value={status} key={status}>{reportStatuses[status].label}</option>)}
          </select>
        </label>
      </FilterBar>
    </>}
    {reports.data && <section className="workspace-panel" aria-label="Danh sách phiếu báo hỏng" aria-busy={reports.loading}>
      {reports.data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng phiếu báo hỏng">
            <table className="workspace-table workspace-stack-table lab-table">
              <thead><tr>
                <th scope="col">Thiết bị</th>
                <th scope="col">Phòng</th>
                <th scope="col">Mô tả</th>
                <th scope="col">Người báo</th>
                <th scope="col">Trạng thái</th>
                <th scope="col">Kết quả xử lý</th>
                {showActions && <th scope="col">Thao tác</th>}
              </tr></thead>
              <tbody>{reports.data.items.map(item => <tr key={item.id}>
                <th scope="row">
                  <div className="badge-list">
                    <strong>{nameWithCode(item.equipment.name, item.equipment.code)}</strong>
                    <EquipmentConditionBadge condition={item.equipment.condition} openReports={item.status === 'DONE' ? 0 : 1} />
                  </div>
                </th>
                <td data-label="Phòng"><RoomLink id={item.room.id} onOpen={onOpen}>{nameWithCode(item.room.name, item.room.code)}</RoomLink></td>
                <td data-label="Mô tả" className="lab-text">{item.description}</td>
                <td data-label="Người báo">
                  <div>
                    {item.reportedBy.name}
                    <span className="record-subtext workspace-tabular">{formatTime(item.createdAt)}</span>
                  </div>
                </td>
                <td data-label="Trạng thái">
                  <div className="badge-list">
                    <ReportStatusBadge status={item.status} />
                    {item.handledBy && <span className="record-subtext">{item.handledBy.name}</span>}
                  </div>
                </td>
                <td data-label="Kết quả xử lý" className="lab-text">{item.outcome ?? <span className="workspace-muted">—</span>}</td>
                {showActions && <td data-label="Thao tác">
                  {item.actions.canStart
                    ? <button className="workspace-button" type="button" disabled={busy} onClick={() => setHandling({ mode: 'start', report: item })}>
                      Nhận xử lý
                    </button>
                    : item.actions.canFinish
                      ? <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setHandling({ mode: 'finish', report: item })}>
                        Hoàn thành
                      </button>
                      : <span className="workspace-muted">—</span>}
                </td>}
              </tr>)}</tbody>
            </table>
          </div>
          {reportId === null && <Pager data={reports.data} page={query.page} noun={noun} onPageChange={showPage} />}
        </>
        : <p className="workspace-empty">
          {reportId !== null
            ? 'Không tìm thấy phiếu này, hoặc bạn không có quyền xem.'
            : filtered
            ? 'Không có phiếu báo hỏng nào khớp bộ lọc.'
            : 'Chưa có phiếu báo hỏng nào. Bạn có thể báo hỏng trực tiếp từ trang chi tiết phòng Lab.'}
        </p>}
    </section>}
    {!reports.data && reports.error === '' && <LoadingPanel />}
    {handling && <ReportHandleDialog
      mode={handling.mode}
      report={handling.report}
      action={action}
      onDone={finishHandling}
      onClose={() => { setHandling(null); if (action.error) reports.reload(); }} />}
  </>;
}
