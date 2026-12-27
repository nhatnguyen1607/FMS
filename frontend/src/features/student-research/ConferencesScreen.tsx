import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { DateInput } from '../../shared/DateInput';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { StatusStrip } from '../../shared/StatusStrip';
import type { StripAlert, StripGroup } from '../../shared/StatusStrip';
import { studentResearchStateLabels } from '../../shared/student-research-words';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { ConferenceForm } from './ConferenceForm';
import { canCreateConference, canDecideConferences, canFilterByFaculty, canSeeUnapprovedConferences } from './student-research-access';
import type { ConferencePage, NamedRef } from './student-research-api';
import {
  conferencesPath,
  emptyConferencesQuery,
  isInvalidDateRange,
  toggleConferenceState,
} from './student-research-query';
import type { ConferencesQuery } from './student-research-query';
import { ConferenceLink, OwnTurnBadge, StudentResearchStateBadge } from './StudentResearchParts';
import type { OpenStudentResearchView } from './StudentResearchParts';

const noun = 'hội thảo';

export function ConferencesScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: ConferencesQuery;
  onQueryChange: Dispatch<SetStateAction<ConferencesQuery>>;
  onOpen: OpenStudentResearchView;
}) {
  const isAdmin = canFilterByFaculty(active);
  const seesUnapproved = canSeeUnapprovedConferences(active);
  const mayCreate = canCreateConference(active);
  const invalidRange = isInvalidDateRange(query);

  const conferences = useServerData<ConferencePage>(conferencesPath(query));
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const action = useAction();
  const [creating, setCreating] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ConferencesQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(conferences, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyConferencesQuery);
  }

  function finishCreating() {
    setCreating(false);
    clearFilters();
    conferences.reload();
  }

  const data = conferences.data;
  const filtered = hasActiveFilters(query);
  const visibleAction = creating ? { notice: action.notice, error: '' } : action;

  const stations: StripGroup[] = data ? [
    ...(seesUnapproved ? [{
      key: 'WAITING',
      label: 'Chờ duyệt',
      amount: data.counts.waiting,
      pressed: query.state === 'WAITING',
      onChoose: () => change({ state: toggleConferenceState(query, 'WAITING'), waiting: '' }),
    }] : []),
    {
      key: 'APPROVED',
      label: studentResearchStateLabels.APPROVED,
      amount: data.counts.approved,
      pressed: query.state === 'APPROVED',
      onChoose: () => change({ state: toggleConferenceState(query, 'APPROVED'), waiting: '' }),
    },
    {
      key: 'WITH_PROCEEDINGS',
      label: 'Có kỷ yếu',
      amount: data.counts.withProceedings,
      pressed: query.state === 'WITH_PROCEEDINGS',
      onChoose: () => change({ state: toggleConferenceState(query, 'WITH_PROCEEDINGS'), waiting: '' }),
    },
  ] : [];

  const alerts: StripAlert[] = data && seesUnapproved ? [{
    key: 'RETURNED',
    icon: 'alert',
    tone: 'danger',
    label: studentResearchStateLabels.RETURNED,
    amount: data.counts.returned,
    pressed: query.state === 'RETURNED',
    onChoose: () => change({ state: toggleConferenceState(query, 'RETURNED'), waiting: '' }),
  }] : [];

  return <>
    <ScreenMessages action={visibleAction} sources={[faculties, conferences]} />
    {invalidRange && <p className="workspace-load-error" role="alert">Từ ngày phải trước hoặc bằng đến ngày.</p>}
    {data && <StatusStrip label="Số hội thảo khoa học theo trạng thái" stations={stations} alerts={alerts} />}

    <div className="sr-conferences-toolbar">
      <FilterBar label="Bộ lọc hội thảo khoa học" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm hội thảo" placeholder="Tên hội thảo hoặc địa điểm" value={searchText} onChange={setSearchText} />
        <label>Từ ngày
          <DateInput value={query.from} max={query.to || undefined} onChange={day => change({ from: day })} />
        </label>
        <label>Đến ngày
          <DateInput value={query.to} min={query.from || undefined} onChange={day => change({ to: day })} />
        </label>
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId })} />}
        {(canDecideConferences(active) || query.waiting === 'true') && (
          <label className="workspace-check">
            <input
              type="checkbox"
              checked={query.waiting === 'true'}
              onChange={event => change(event.target.checked ? { waiting: 'true', state: '' } : { waiting: '' })} />
            <span>Chờ tôi xử lý</span>
          </label>
        )}
      </FilterBar>
    </div>

    {!creating && mayCreate && (
      <div className="workspace-actions">
        <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
          <Icon name="calendar" size={18} />Lập kế hoạch hội thảo
        </button>
      </div>
    )}

    {creating && <ConferenceForm mode="create" action={action} onDone={finishCreating} onCancel={() => setCreating(false)} />}

    {data && !invalidRange ? <section className="workspace-panel" aria-label="Danh sách hội thảo khoa học" aria-busy={conferences.loading}>
      {data.items.length > 0 ? <>
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng hội thảo khoa học">
          <table className="workspace-table workspace-stack-table sr-table">
            <thead><tr>
              <th scope="col">Hội thảo</th>
              <th scope="col">Ngày tổ chức</th>
              <th scope="col">Địa điểm</th>
              <th scope="col">Trạng thái</th>
              <th scope="col">Kỷ yếu</th>
            </tr></thead>
            <tbody>{data.items.map(item => <tr key={item.id}>
              <th scope="row">
                <ConferenceLink id={item.id} onOpen={onOpen}>{item.name}</ConferenceLink>
                {isAdmin && <span className="record-subtext">{item.faculty.name}</span>}
              </th>
              <td data-label="Ngày tổ chức" className="workspace-tabular sr-year">{formatDay(item.heldOn)}</td>
              <td data-label="Địa điểm">{item.place}</td>
              <td data-label="Trạng thái">
                <div className="badge-list">
                  <StudentResearchStateBadge state={item.state} />
                  {item.mayDecide && <OwnTurnBadge state={item.state} />}
                </div>
              </td>
              <td data-label="Kỷ yếu">
                {item.hasProceedings
                  ? <StatusBadge tone="success">Đã có</StatusBadge>
                  : <span className="workspace-muted">Chưa có</span>}
              </td>
            </tr>)}</tbody>
          </table>
        </div>
        <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : (
        <p className="workspace-empty">
          {filtered
            ? 'Không có hội thảo nào khớp bộ lọc.'
            : mayCreate
              ? 'Chưa có hội thảo khoa học nào. Chọn Lập kế hoạch hội thảo để tạo hội thảo đầu tiên.'
              : 'Chưa có hội thảo khoa học nào trong phạm vi của bạn.'}
        </p>
      )}
    </section> : !invalidRange && conferences.error === '' && <LoadingPanel />}
  </>;
}
