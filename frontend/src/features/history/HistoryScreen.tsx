import { Fragment, useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { changeFilters } from '../../shared/list-query';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import type { HistoryItem, HistoryPage, HistorySource } from './history-api';
import { diffValues } from './history-diff';
import { emptyHistoryQuery, hasActiveHistoryFilters, historyPath, isInvalidDateRange } from './history-query';
import type { HistoryQuery } from './history-query';
import {
  describeAction,
  describeRecordType,
  hiddenValuesNotice,
  missingRecordText,
  recordTypeLabels,
  sourceOptions,
} from './history-words';
import type { RecordType } from './history-words';

const noun = 'lượt thao tác';

export function HistoryScreen({ query, onQueryChange }: {
  query: HistoryQuery;
  onQueryChange: Dispatch<SetStateAction<HistoryQuery>>;
}) {
  const invalidRange = isInvalidDateRange(query);
  const history = useServerData<HistoryPage>(historyPath(query));
  const [openIds, setOpenIds] = useState<Record<string, boolean>>({});

  const change = useCallback((changes: Partial<Omit<HistoryQuery, 'page'>>) => {
    setOpenIds({});
    onQueryChange(old => changeFilters(old, changes));
  }, [onQueryChange]);
  const showPage = useCallback((page: number) => {
    setOpenIds({});
    onQueryChange(old => ({ ...old, page }));
  }, [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(history, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    setOpenIds({});
    onQueryChange(emptyHistoryQuery);
  }

  function toggleRow(id: string) {
    setOpenIds(current => ({ ...current, [id]: !current[id] }));
  }

  const filtered = hasActiveHistoryFilters(query);
  const data = history.data;

  return <>
    <SourceErrors sources={[history]}>
      {invalidRange && <p className="workspace-load-error" role="alert">Ngày bắt đầu phải trước ngày kết thúc.</p>}
    </SourceErrors>
    <div className="history-toolbar">
      <FilterBar label="Bộ lọc lịch sử thao tác" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Người thực hiện" placeholder="Tên, email hoặc mã cán bộ" value={searchText} onChange={setSearchText} />
        <label>Loại dữ liệu
          <select value={query.recordType} onChange={event => change({ recordType: event.target.value as '' | RecordType })}>
            <option value="">Tất cả loại dữ liệu</option>
            {Object.entries(recordTypeLabels).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
          </select>
        </label>
        <label>Nguồn
          <select value={query.source} onChange={event => change({ source: event.target.value as HistorySource })}>
            {sourceOptions.map(option => <option value={option.value} key={option.value || 'all'}>{option.label}</option>)}
          </select>
        </label>
        <label>Từ ngày
          <input type="date" value={query.from} max={query.to || undefined} onChange={event => change({ from: event.target.value })} />
        </label>
        <label>Đến ngày
          <input type="date" value={query.to} min={query.from || undefined} onChange={event => change({ to: event.target.value })} />
        </label>
      </FilterBar>
    </div>
    {data && !invalidRange ? <section className="workspace-panel" aria-label="Danh sách lịch sử thao tác" aria-busy={history.loading}>
      {data.items.length > 0 ? <>
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng lịch sử thao tác">
          <table className="workspace-table workspace-stack-table history-table">
            <thead><tr>
              <th scope="col">Thời gian</th>
              <th scope="col">Người thực hiện</th>
              <th scope="col">Thao tác</th>
              <th scope="col">Loại dữ liệu</th>
              <th scope="col">Dữ liệu</th>
              <th scope="col">Địa chỉ IP</th>
              <th scope="col">Thay đổi</th>
            </tr></thead>
            <tbody>{data.items.map(item => {
              const expanded = Boolean(openIds[item.id]);
              return <Fragment key={item.id}>
                <tr>
                  <td data-label="Thời gian" className="workspace-tabular history-time">{formatTime(item.at)}</td>
                  <td data-label="Người thực hiện">
                    {item.person
                      ? <>
                        <strong>{item.person.name}</strong>
                        {item.person.email && <span className="history-person-email">{item.person.email}</span>}
                      </>
                      : <span>Hệ thống</span>}
                  </td>
                  <td data-label="Thao tác">{describeAction(item.action)}</td>
                  <td data-label="Loại dữ liệu">{describeRecordType(item.recordType)}</td>
                  <td data-label="Dữ liệu">{item.recordName ?? <span className="workspace-muted">{missingRecordText}</span>}</td>
                  <td data-label="Địa chỉ IP" className="workspace-tabular history-ip">{item.ipAddress ?? <span className="workspace-muted">—</span>}</td>
                  <td data-label="Thay đổi">
                    <button
                      className="workspace-button workspace-quiet"
                      type="button"
                      aria-expanded={expanded}
                      aria-label={`${expanded ? 'Ẩn' : 'Xem'} thay đổi: ${describeAction(item.action)}, ${item.recordName ?? missingRecordText}, ${formatTime(item.at)}`}
                      onClick={() => toggleRow(item.id)}>
                      {expanded ? 'Ẩn thay đổi' : 'Xem thay đổi'}
                    </button>
                  </td>
                </tr>
                {expanded && <HistoryDetailRow item={item} />}
              </Fragment>;
            })}</tbody>
          </table>
        </div>
        <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : <p className="workspace-empty">{filtered ? 'Không có lịch sử thao tác nào khớp bộ lọc.' : 'Chưa có lịch sử thao tác nào.'}</p>}
    </section> : !invalidRange && history.error === '' && <LoadingPanel />}
  </>;
}

function HistoryDetailRow({ item }: { item: HistoryItem }) {
  if (item.valuesHidden) {
    return <tr className="history-detail-row"><td colSpan={7}>
      <p className="workspace-muted">{hiddenValuesNotice}</p>
    </td></tr>;
  }
  const diffs = diffValues(item.oldValue, item.newValue, item.names, item.recordType);
  if (diffs.length === 0) {
    return <tr className="history-detail-row"><td colSpan={7}>
      <p className="workspace-muted">Không có thay đổi chi tiết.</p>
    </td></tr>;
  }
  return <tr className="history-detail-row"><td colSpan={7}>
    <ul className="history-diff-list">
      {diffs.map(diff => <li key={diff.key} className="history-diff-item">
        <span className="history-diff-field">{diff.label}</span>
        <div className="history-diff-side">
          <span className="history-diff-side-label">Trước</span>
          <ul className="history-diff-lines">{diff.before.map((line, index) => <li key={index}>{line}</li>)}</ul>
        </div>
        <div className="history-diff-side">
          <span className="history-diff-side-label">Sau</span>
          <ul className="history-diff-lines">{diff.after.map((line, index) => <li key={index}>{line}</li>)}</ul>
        </div>
      </li>)}
    </ul>
  </td></tr>;
}
