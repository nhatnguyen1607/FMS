import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { ExportButton } from '../../shared/ExportButton';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { academicYears, currentSemester, formatTime, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { YearFilter } from '../../shared/YearFilter';
import { describeWithdrawRequest } from './author-requests';
import { DeclareForm } from './DeclareForm';
import { OutputStrip } from './OutputStrip';
import { OutputsTable, OwnOutputsTable } from './OutputTables';
import { canDecideOutputs, canExportOutputs } from './research-access';
import { authorRoles, categories } from './research-api';
import type { Department, OutputPage, OwnRequest } from './research-api';
import { emptyOutputsQuery, outputsExportPath, outputsPath } from './research-query';
import type { CategoryFilter, OutputsQuery } from './research-query';
import type { OpenView } from './ResearchParts';

const noun = 'công trình';

type ListProps = { active: Assignment; query: OutputsQuery; onQueryChange: Dispatch<SetStateAction<OutputsQuery>>; onOpen: OpenView };

/** The outputs of the person, where new ones are declared, or the outputs of everybody in the scope of the role. */
export function OutputsScreen({ area, active, query, onQueryChange, onOpen }: ListProps & { area: 'outputs' | 'my-research' }) {
  const isOwnList = area === 'my-research';
  const choosesDepartment = !isOwnList && active.role !== 'DepartmentHead';
  const semesters = useServerData<Semester[]>('/semesters');
  const departments = useServerData<Department[]>(choosesDepartment ? '/research-outputs/departments' : null);
  const outputs = useServerData<OutputPage>(outputsPath(query, isOwnList));
  const ownRequests = useServerData<OwnRequest[]>(isOwnList ? '/research-outputs/requests' : null);
  const action = useAction();
  const [declaring, setDeclaring] = useState(false);
  const [withdrawing, setWithdrawing] = useState<OwnRequest | null>(null);
  const years = academicYears(semesters.data ?? []);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<OutputsQuery>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(outputs, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyOutputsQuery);
  }

  function finishDeclaring() {
    setDeclaring(false);
    clearFilters();
    outputs.reload();
    if (isOwnList) ownRequests.reload();
  }

  function finishWithdraw() {
    setWithdrawing(null);
    ownRequests.reload();
    outputs.reload();
  }

  function closeWithdraw() {
    setWithdrawing(null);
    if (action.error) {
      ownRequests.reload();
      outputs.reload();
    }
  }

  return <>
    <ScreenMessages action={action} sources={[semesters, departments, outputs, ownRequests]} />
    {outputs.data && <OutputStrip counts={outputs.data.counts} status={query.status} onChoose={status => change({ status, waiting: '' })} />}
    <FilterBar label="Bộ lọc công trình" total={outputs.data?.total} noun={noun} active={hasActiveFilters(query)} onClear={clearFilters}>
      <SearchFilter label="Tìm công trình" placeholder={isOwnList ? 'Tên công trình hoặc DOI' : 'Tên, DOI hoặc giảng viên'} value={searchText} onChange={setSearchText} />
      <YearFilter years={years} value={query.academicYear} allLabel="Tất cả năm học" onChange={academicYear => change({ academicYear })} />
      {choosesDepartment && <DepartmentFilter departments={departments.data ?? []} facultyId={active.facultyId}
        value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
      <label>Loại công trình
        <select value={query.category} onChange={event => change({ category: event.target.value as CategoryFilter })}>
          <option value="">Tất cả các loại</option>
          <option value="INDEXED">ISI và Scopus</option>
          {Object.entries(categories).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>
      {((!isOwnList && canDecideOutputs(active)) || query.waiting === 'true') && (
        <label className="workspace-check">
          <input
            type="checkbox"
            checked={query.waiting === 'true'}
            onChange={event => change(event.target.checked ? { waiting: 'true', status: '' } : { waiting: '' })} />
          <span>Chờ tôi xử lý</span>
        </label>
      )}
    </FilterBar>
    {!isOwnList && canExportOutputs(active.role) && <div className="workspace-actions">
      <ExportButton path={outputsExportPath(query)} fallbackName="nghien-cuu.xlsx" />
    </div>}
    {isOwnList && !declaring && years.length > 0 && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => setDeclaring(true)}><Icon name="research" size={18} />Kê khai công trình</button>
    </div>}
    {isOwnList && years.length === 0 && semesters.data && <p className="workspace-notice tone-warning research-form">Chưa nhận được năm học từ Phòng Đào tạo nên chưa kê khai được.</p>}
    {declaring && <DeclareForm years={years} initialYear={String(currentSemester(semesters.data ?? [], todayText())?.academicYear ?? '')} action={action}
      onDone={finishDeclaring} onCancel={() => setDeclaring(false)} onOpen={onOpen} />}
    {isOwnList && ownRequests.data && ownRequests.data.length > 0 && (
      <OwnRequestsPanel requests={ownRequests.data} busy={action.busy || ownRequests.loading} onWithdraw={setWithdrawing} />
    )}
    {outputs.data && <section className="workspace-panel" aria-label="Danh sách công trình" aria-busy={outputs.loading}>
      {outputs.data.items.length > 0
        ? <>
          {isOwnList ? <OwnOutputsTable outputs={outputs.data.items} onOpen={onOpen} /> : <OutputsTable outputs={outputs.data.items} onOpen={onOpen} />}
          <Pager data={outputs.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">{describeEmptyList(isOwnList, hasActiveFilters(query))}</p>}
    </section>}
    {!outputs.data && outputs.error === '' && <LoadingPanel />}
    {withdrawing && <WithdrawRequestDialog key={withdrawing.id} request={withdrawing} action={action} onDone={finishWithdraw} onClose={closeWithdraw} />}
  </>;
}

function OwnRequestsPanel({ requests, busy, onWithdraw }: {
  requests: readonly OwnRequest[];
  busy: boolean;
  onWithdraw: (request: OwnRequest) => void;
}) {
  return <section className="workspace-panel research-requests" aria-label="Yêu cầu liên kết đang chờ xác nhận">
    <div className="workspace-panel-header">
      <h2>Yêu cầu liên kết đang chờ xác nhận</h2>
      <span className="workspace-count">{formatNumber(requests.length)}</span>
    </div>
    <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng yêu cầu liên kết đang chờ xác nhận">
      <table className="workspace-table workspace-stack-table">
        <thead><tr>
          <th scope="col">Công trình</th>
          <th scope="col">Người kê khai</th>
          <th scope="col">Vai trò</th>
          <th scope="col">Gửi lúc</th>
          <th scope="col">Thao tác</th>
        </tr></thead>
        <tbody>{requests.map(request => <tr key={request.id}>
          <th scope="row">{request.title}</th>
          <td data-label="Người kê khai">{request.declaredBy}</td>
          <td data-label="Vai trò">{authorRoles[request.role]}</td>
          <td data-label="Gửi lúc" className="workspace-tabular">{formatTime(request.requestedAt)}</td>
          <td data-label="Thao tác">
            <button className="workspace-button workspace-danger" type="button" disabled={busy}
              aria-label={`Rút yêu cầu liên kết vào công trình ${request.title}`}
              onClick={() => onWithdraw(request)}>Rút yêu cầu</button>
          </td>
        </tr>)}</tbody>
      </table>
    </div>
  </section>;
}

function WithdrawRequestDialog({ request, action, onDone, onClose }: {
  request: OwnRequest;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [sent, setSent] = useState(false);
  const copy = describeWithdrawRequest(request);

  function confirm() {
    setSent(true);
    void action.run({ path: copy.endpoint, method: 'DELETE', success: copy.success, onSuccess: onDone });
  }

  return <ConfirmDialog heading={copy.heading} confirmLabel={copy.confirmLabel} danger
    busy={action.busy} error={sent ? action.error : ''} onConfirm={confirm} onClose={onClose}>
    <p>{copy.message}</p>
  </ConfirmDialog>;
}

function describeEmptyList(isOwnList: boolean, filtered: boolean): string {
  if (filtered) return 'Không có công trình nào khớp bộ lọc.';
  return isOwnList ? 'Bạn chưa có công trình nào. Chọn Kê khai công trình để thêm công trình đầu tiên.' : 'Chưa có công trình nào được kê khai.';
}
