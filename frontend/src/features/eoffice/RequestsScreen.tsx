import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { requestKindLabels } from '../../shared/request-words';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canCreateReferral, canDecideRequests, isDeanOfFaculty, ownRequestKindsFor, skipsDepartmentStep } from './eoffice-access';
import { deanCannotCreateNotice, noDelegationNotice, requestStatuses } from './eoffice-api';
import type { DepartmentOption, RequestKind, RequestPage, RequestStatus } from './eoffice-api';
import type { OpenView } from './EOfficeParts';
import { emptyRequestsQuery, requestsPath } from './eoffice-query';
import type { RequestsQuery } from './eoffice-query';
import { RequestForm } from './RequestForm';
import { RequestsTable } from './RequestsTable';
import { RequestStrip } from './RequestStrip';

const noun = 'đơn';
const allStatuses: readonly RequestStatus[] = ['DRAFT', 'PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN', 'CANCELLED'];

export function RequestsScreen({ area, active, assignments, query, onQueryChange, onOpen }: {
  area: 'requests' | 'my-requests';
  active: Assignment;
  assignments: readonly Assignment[];
  query: RequestsQuery;
  onQueryChange: Dispatch<SetStateAction<RequestsQuery>>;
  onOpen: OpenView;
}) {
  const isOwnList = area === 'my-requests';
  const isAdmin = active.role === 'Admin';
  const isViceDean = !isOwnList && active.role === 'ViceDean';
  const showDraft = isOwnList || active.role === 'Secretary';
  const choosesDepartment = !isOwnList && active.role !== 'DepartmentHead';

  const requests = useServerData<RequestPage>(requestsPath(query, isOwnList));
  const faculties = useServerData<{ id: string; name: string }[]>(!isOwnList && isAdmin ? '/faculties' : null);
  const canLoadDepartments = choosesDepartment && (!isViceDean || Boolean(requests.data?.delegation));
  const departments = useServerData<DepartmentOption[]>(canLoadDepartments ? '/requests/departments' : null);
  const action = useAction();
  const [creating, setCreating] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<RequestsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(requests, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyRequestsQuery);
  }

  function finishCreating() {
    setCreating(false);
    clearFilters();
    requests.reload();
  }

  const visibleAction = creating ? { notice: action.notice, error: '' } : action;

  if (isViceDean && !requests.data) {
    return <>
      <ScreenMessages action={visibleAction} sources={[requests]} />
      {requests.error === '' && <LoadingPanel />}
    </>;
  }

  if (isViceDean && requests.data && requests.data.delegation === null) {
    return <>
      <ScreenMessages action={visibleAction} sources={[requests]} />
      <section className="workspace-panel" aria-label="Thông báo ủy quyền">
        <p className="workspace-empty">{noDelegationNotice}</p>
      </section>
    </>;
  }

  const delegation = requests.data?.delegation ?? null;
  const statusChoices = showDraft ? allStatuses : allStatuses.filter(status => status !== 'DRAFT');
  const isDean = isDeanOfFaculty(active, assignments);
  const allowCreateOwn = isOwnList && !isDean;
  const allowCreateReferral = !isOwnList && canCreateReferral(active) && !isDean;
  const isFiltered = hasActiveFilters(query);

  return <>
    <ScreenMessages action={visibleAction} sources={[faculties, departments, requests]} />
    {delegation && (
      <p className="workspace-notice eoffice-delegation-banner">
        Bạn được ủy quyền duyệt đơn từ {formatDay(delegation.startsOn)} đến {formatDay(delegation.endsOn)}.
      </p>
    )}
    {requests.data && <RequestStrip counts={requests.data.counts} query={query} showDraft={showDraft} mayDecide={!isOwnList && canDecideRequests(active)} onChoose={change} />}
    <FilterBar label="Bộ lọc đơn từ" total={requests.data?.total} noun={noun} active={isFiltered} onClear={clearFilters}>
      <SearchFilter
        label="Tìm đơn"
        placeholder={isOwnList ? 'Mã đơn hoặc tiêu đề' : 'Mã đơn, tiêu đề hoặc người tạo'}
        value={searchText}
        onChange={setSearchText} />
      <label>Loại đơn
        <select value={query.kind} onChange={event => change({ kind: event.target.value as '' | RequestKind })}>
          <option value="">Tất cả loại đơn</option>
          {Object.entries(requestKindLabels).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
        </select>
      </label>
      <label>Trạng thái
        <select value={query.status} onChange={event => change({ status: event.target.value as '' | RequestStatus, waiting: '', overdue: '' })}>
          <option value="">Tất cả trạng thái</option>
          {statusChoices.map(status => <option value={status} key={status}>{requestStatuses[status].label}</option>)}
        </select>
      </label>
      {!isOwnList && isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
      {choosesDepartment && <DepartmentFilter departments={departments.data ?? []} facultyId={isAdmin ? query.facultyId : active.facultyId}
        value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
    </FilterBar>
    {isDean && (isOwnList || canCreateReferral(active)) && <p className="workspace-hint eoffice-form">{deanCannotCreateNotice}</p>}
    {!creating && allowCreateOwn && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
        <Icon name="document" size={18} />Tạo đơn
      </button>
    </div>}
    {!creating && allowCreateReferral && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
        <Icon name="document" size={18} />Soạn giấy giới thiệu
      </button>
    </div>}
    {creating && <RequestForm
      mode="create"
      fixedKind={allowCreateReferral ? 'REFERRAL' : undefined}
      kinds={ownRequestKindsFor(active)}
      skipsDepartment={skipsDepartmentStep(active, assignments)}
      action={action}
      onDone={finishCreating}
      onCancel={() => setCreating(false)} />}
    {requests.data && <section className="workspace-panel" aria-label="Danh sách đơn từ" aria-busy={requests.loading}>
      {requests.data.items.length > 0
        ? <>
          <RequestsTable items={requests.data.items} isOwnList={isOwnList} showFaculty={isAdmin} onOpen={onOpen} />
          <Pager data={requests.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">{describeEmptyList(allowCreateOwn, allowCreateReferral, isFiltered)}</p>}
    </section>}
    {!requests.data && requests.error === '' && <LoadingPanel />}
  </>;
}

function describeEmptyList(mayCreateOwn: boolean, mayCreateReferral: boolean, filtered: boolean): string {
  if (filtered) return 'Không có đơn nào khớp bộ lọc.';
  if (mayCreateOwn) return 'Bạn chưa có đơn nào. Chọn Tạo đơn để gửi đề xuất đầu tiên.';
  if (mayCreateReferral) return 'Chưa có đơn nào. Chọn Soạn giấy giới thiệu để tạo giấy giới thiệu thực tập.';
  return 'Chưa có đơn nào trong phạm vi của bạn.';
}
