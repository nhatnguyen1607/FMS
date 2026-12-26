import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { advisingEntryKindLabels } from './advising-words';
import type { AdvisingEntryKind } from './advising-words';
import { DateInput } from '../../shared/DateInput';
import { ExportButton } from '../../shared/ExportButton';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canExportNotebook, canFilterByFaculty, canWriteEntry } from './advising-access';
import { noAdvisedClassesText } from './advising-api';
import type { ClassRef, EntriesPage, NamedRef } from './advising-api';
import {
  emptyEntriesQuery,
  entriesExportPath,
  entriesPath,
  isInvalidDateRange,
  toggleEntriesKind,
} from './advising-query';
import type { EntriesQuery } from './advising-query';
import { EntryKindBadge, EntryLink } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';
import { EntryForm } from './EntryForm';

const noun = 'ghi nhận';

export function NotebookScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: EntriesQuery;
  onQueryChange: Dispatch<SetStateAction<EntriesQuery>>;
  onOpen: OpenAdvisingView;
}) {
  const isAdmin = canFilterByFaculty(active);
  const mayWrite = canWriteEntry(active);
  const mayExport = canExportNotebook(active);
  const invalidRange = isInvalidDateRange(query);

  const classOptions = useServerData<ClassRef[]>('/advising/classes/options');
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const entries = useServerData<EntriesPage>(entriesPath(query));
  const action = useAction();
  const [creating, setCreating] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<EntriesQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(entries, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyEntriesQuery);
  }

  function finishCreating() {
    setCreating(false);
    clearFilters();
    entries.reload();
  }

  const data = entries.data;
  const filtered = hasActiveFilters(query);
  const exportUrl = mayExport ? entriesExportPath({ ...query, search: searchText }) : null;
  const noClasses = mayWrite && classOptions.data?.length === 0;
  const visibleAction = creating ? { notice: action.notice, error: '' } : action;

  return <>
    <ScreenMessages action={visibleAction} sources={[classOptions, faculties, entries]} />
    {invalidRange && <p className="workspace-load-error" role="alert">Từ ngày phải trước hoặc bằng đến ngày.</p>}
    {data && <StatusStrip
      label="Số ghi nhận theo loại"
      stations={[
        {
          key: 'CLASS_MEETING',
          label: advisingEntryKindLabels.CLASS_MEETING,
          amount: data.counts.meetings,
          pressed: query.kind === 'CLASS_MEETING',
          onChoose: () => change({ kind: toggleEntriesKind(query, 'CLASS_MEETING') }),
        },
        {
          key: 'COUNSELLING',
          label: advisingEntryKindLabels.COUNSELLING,
          amount: data.counts.counselling,
          pressed: query.kind === 'COUNSELLING',
          onChoose: () => change({ kind: toggleEntriesKind(query, 'COUNSELLING') }),
        },
      ]} />}
    <div className="advising-toolbar">
      <FilterBar label="Bộ lọc sổ tay cố vấn" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm ghi nhận" placeholder="Lớp, sinh viên, người ghi hoặc nội dung" value={searchText} onChange={setSearchText} />
        <label>Lớp
          <select value={query.classId} onChange={event => change({ classId: event.target.value })}>
            <option value="">Tất cả lớp</option>
            {(classOptions.data ?? []).map(item => (
              <option value={item.id} key={item.id}>Lớp {item.code}</option>
            ))}
          </select>
        </label>
        <label>Loại
          <select value={query.kind} onChange={event => change({ kind: event.target.value as '' | AdvisingEntryKind })}>
            <option value="">Tất cả loại</option>
            <option value="CLASS_MEETING">{advisingEntryKindLabels.CLASS_MEETING}</option>
            <option value="COUNSELLING">{advisingEntryKindLabels.COUNSELLING}</option>
          </select>
        </label>
        {isAdmin && <FacultyFilter
          faculties={faculties.data ?? []}
          value={query.facultyId}
          onChange={facultyId => change({ facultyId, classId: '' })} />}
        <label>Từ ngày
          <DateInput value={query.from} max={query.to || undefined} onChange={day => change({ from: day })} />
        </label>
        <label>Đến ngày
          <DateInput value={query.to} min={query.from || undefined} onChange={day => change({ to: day })} />
        </label>
      </FilterBar>
    </div>
    {!creating && (exportUrl !== null || (mayWrite && (classOptions.data?.length ?? 0) > 0)) && (
      <div className="workspace-actions workspace-inline">
        {exportUrl !== null && <ExportButton path={exportUrl} fallbackName="so-tay-co-van.xlsx" />}
        {mayWrite && (classOptions.data?.length ?? 0) > 0 && (
          <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
            <Icon name="document" size={18} />Ghi sổ tay
          </button>
        )}
      </div>
    )}
    {creating && (
      <EntryForm
        mode="create"
        classOptions={classOptions.data ?? []}
        action={action}
        onDone={finishCreating}
        onCancel={() => setCreating(false)} />
    )}
    {data && !invalidRange ? <section className="workspace-panel" aria-label="Danh sách ghi nhận sổ tay" aria-busy={entries.loading}>
      {data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng sổ tay cố vấn">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Ngày</th>
                <th scope="col">Lớp</th>
                <th scope="col">Loại</th>
                <th scope="col">Sinh viên</th>
                <th scope="col">Nội dung</th>
                <th scope="col">Người ghi</th>
                <th scope="col">Biên bản</th>
              </tr></thead>
              <tbody>{data.items.map(entry => (
                <tr key={entry.id}>
                  <td data-label="Ngày" className="workspace-tabular">{formatDay(entry.heldOn)}</td>
                  <td data-label="Lớp" className="workspace-tabular">Lớp {entry.class.code}</td>
                  <td data-label="Loại"><EntryKindBadge kind={entry.kind} /></td>
                  <td data-label="Sinh viên">
                    {entry.student ? nameWithCode(entry.student.name, entry.student.code) : <span className="workspace-muted">—</span>}
                  </td>
                  <td data-label="Nội dung">
                    <EntryLink id={entry.id} onOpen={onOpen}>{entry.updatedAt ? 'Xem ghi nhận (Đã sửa)' : 'Xem ghi nhận'}</EntryLink>
                    <span className="advising-snippet">{entry.content}</span>
                  </td>
                  <td data-label="Người ghi">{entry.writtenBy.name}</td>
                  <td data-label="Biên bản">{entry.hasFile ? 'Có PDF' : <span className="workspace-muted">—</span>}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
          <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có ghi nhận nào khớp bộ lọc.'
            : noClasses
              ? noAdvisedClassesText
              : mayWrite
                ? 'Chưa có ghi nhận sổ tay nào. Chọn Ghi sổ tay để thêm ghi nhận đầu tiên.'
                : 'Chưa có ghi nhận sổ tay nào trong phạm vi của bạn.'}
        </p>}
    </section> : !invalidRange && entries.error === '' && <LoadingPanel />}
  </>;
}
