import { Fragment, useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { AppLink } from '../../shared/AppLink';
import { DateInput } from '../../shared/DateInput';
import { changeFilters } from '../../shared/list-query';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import type { HistoryItem, HistoryPage, HistorySource } from './history-api';
import { diffValues } from './history-diff';
import { describeActor, describeDeed, describeRecord } from './history-sentence';
import { emptyHistoryQuery, hasActiveHistoryFilters, historyPath, isInvalidDateRange } from './history-query';
import type { HistoryQuery, TypeFilter } from './history-query';
import {
  describeAction,
  describeHiddenValues,
  describeRecordType,
  everyTypeLabels,
  recordTypeLabels,
  sourceOptions,
} from './history-words';

export type HistoryTarget = { href: string; open: () => void };

const noun = 'lượt thao tác';

export function HistoryScreen({ query, onQueryChange, resolveTarget }: {
  query: HistoryQuery;
  onQueryChange: Dispatch<SetStateAction<HistoryQuery>>;
  resolveTarget?: (item: Pick<HistoryItem, 'recordType' | 'recordId' | 'recordName'>) => HistoryTarget | null;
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
        <SearchFilter label="Tìm kiếm" placeholder="Người, tên hoặc mã" value={searchText} onChange={setSearchText} />
        <label>Loại dữ liệu
          <select value={query.recordType} onChange={event => change({ recordType: event.target.value as TypeFilter })}>
            {Object.entries({ ...everyTypeLabels, ...recordTypeLabels }).map(([id, label]) => <option value={id} key={id}>{label}</option>)}
          </select>
        </label>
        <label>Nguồn
          <select value={query.source} onChange={event => change({ source: event.target.value as HistorySource })}>
            {sourceOptions.map(option => <option value={option.value} key={option.value || 'all'}>{option.label}</option>)}
          </select>
        </label>
        <label>Từ ngày
          <DateInput value={query.from} max={query.to || undefined} onChange={day => change({ from: day })} />
        </label>
        <label>Đến ngày
          <DateInput value={query.to} min={query.from || undefined} onChange={day => change({ to: day })} />
        </label>
      </FilterBar>
    </div>
    {data && !invalidRange ? <section className="workspace-panel" aria-label="Danh sách lịch sử thao tác" aria-busy={history.loading}>
      {data.items.length > 0 ? <>
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng lịch sử thao tác">
          <table className="workspace-table workspace-stack-table history-table">
            <thead><tr>
              <th scope="col">Thời gian</th>
              <th scope="col">Thao tác</th>
              <th scope="col">Loại dữ liệu</th>
              <th scope="col">Chi tiết</th>
            </tr></thead>
            <tbody>{data.items.map(item => {
              const expanded = Boolean(openIds[item.id]);
              const record = describeRecord(item);
              const target = resolveTarget?.(item) ?? null;
              return <Fragment key={item.id}>
                <tr>
                  <td data-label="Thời gian" className="workspace-tabular history-time">{formatTime(item.at)}</td>
                  <td data-label="Thao tác" className="history-sentence">
                    <span>
                      <strong>{describeActor(item)}</strong> {describeDeed(item.action)}
                      {record && <>: {target ? <AppLink className="record-link" href={target.href} onFollow={target.open}>{record}</AppLink> : <strong>{record}</strong>}</>}
                    </span>
                  </td>
                  <td data-label="Loại dữ liệu">{describeRecordType(item.recordType)}</td>
                  <td data-label="Chi tiết">
                    <button
                      className="workspace-button workspace-quiet"
                      type="button"
                      aria-expanded={expanded}
                      aria-label={`${expanded ? 'Ẩn' : 'Xem'} chi tiết: ${[describeAction(item.action), record].filter(Boolean).join(', ')}, ${formatTime(item.at)}`}
                      onClick={() => toggleRow(item.id)}>
                      {expanded ? 'Ẩn chi tiết' : 'Xem chi tiết'}
                    </button>
                  </td>
                </tr>
                {expanded && <HistoryDetailRow item={item} record={record} target={target} />}
              </Fragment>;
            })}</tbody>
          </table>
        </div>
        <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : <p className="workspace-empty">{filtered ? 'Không có lịch sử thao tác nào khớp bộ lọc.' : 'Chưa có lịch sử thao tác nào.'}</p>}
    </section> : !invalidRange && history.error === '' && <LoadingPanel />}
  </>;
}

function HistoryDetailRow({ item, record, target }: { item: HistoryItem; record: string; target: HistoryTarget | null }) {
  return <tr className="history-detail-row"><td colSpan={4}>
    <dl className="history-facts">
      <div><dt>Người thực hiện</dt><dd>{describeActor(item)}{item.person?.email && <span className="history-person-email">{item.person.email}</span>}</dd></div>
      <div><dt>Thời gian</dt><dd className="workspace-tabular">{formatTime(item.at)}</dd></div>
      <div><dt>Thao tác</dt><dd>{describeAction(item.action)}</dd></div>
      {record && <div><dt>{describeRecordType(item.recordType)}</dt><dd>{target ? <AppLink className="record-link" href={target.href} onFollow={target.open}>{record}</AppLink> : record}</dd></div>}
      {item.ipAddress && <div><dt>Địa chỉ IP</dt><dd className="workspace-tabular">{item.ipAddress}</dd></div>}
    </dl>
    <HistoryChanges item={item} />
  </td></tr>;
}

function HistoryChanges({ item }: { item: HistoryItem }) {
  if (item.valuesHidden) return <p className="workspace-muted">{describeHiddenValues(item.recordType)}</p>;
  const diffs = diffValues(item.oldValue, item.newValue, item.names, item.recordType);
  if (diffs.length === 0) return <p className="workspace-muted">Không có thay đổi chi tiết.</p>;
  const isNew = item.oldValue === null;
  return <ul className={isNew ? 'history-diff-list is-new' : 'history-diff-list'} aria-label="Nội dung thay đổi">
    {diffs.map(diff => <li key={diff.key} className="history-diff-item">
      <span className="history-diff-field">{diff.label}</span>
      {!isNew && <DiffSide label="Trước" lines={diff.before} />}
      <DiffSide label={isNew ? 'Giá trị' : 'Sau'} lines={diff.after} />
    </li>)}
  </ul>;
}

function DiffSide({ label, lines }: { label: string; lines: readonly string[] }) {
  return <div className="history-diff-side">
    <span className="history-diff-side-label">{label}</span>
    <ul className="history-diff-lines">{lines.map((line, index) => <li key={index}>{line}</li>)}</ul>
  </div>;
}
