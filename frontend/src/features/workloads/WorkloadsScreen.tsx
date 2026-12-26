import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { ExportButton } from '../../shared/ExportButton';
import { changeFilters } from '../../shared/list-query';
import { DepartmentFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { academicYearName, formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { isDeanInPerson } from '../../shared/session';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { YearFilter } from '../../shared/YearFilter';
import { NoYears } from './NoYears';
import { useYears } from './use-years';
import { canExportWorkloads } from './workloads-access';
import { emptyWorkloadsQuery, hasFilters, workloadsExportPath, workloadsPath, workloadStates } from './workloads-api';
import type { WorkloadPage, WorkloadsQuery, WorkloadState, YearState } from './workloads-api';
import { MissingHoursTable, WorkloadsTable } from './WorkloadTables';

const noun = roleLabels.Lecturer.toLocaleLowerCase('vi-VN');

/** The hours of a faculty for the Dean, or who is short of teaching hours for a department head. */
export function WorkloadsScreen({ active, query, onQueryChange }: {
  active: Assignment; query: WorkloadsQuery; onQueryChange: Dispatch<SetStateAction<WorkloadsQuery>>;
}) {
  const isDean = active.role === 'Dean';
  const { semesters, years, currentYear } = useYears();
  const departments = useServerData<{ id: string; name: string; facultyId: string }[]>(isDean ? '/lecturers/departments' : null);
  const workloads = useServerData<WorkloadPage>(workloadsPath(query, currentYear));
  const action = useAction();
  const [closing, setClosing] = useState(false);
  const year = query.year ?? currentYear;

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<WorkloadsQuery>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(workloads, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange({ ...emptyWorkloadsQuery, year: query.year });
  }

  function endClosing() {
    setClosing(false);
    workloads.reload();
  }

  function closeYear() {
    void action.run({
      path: '/workloads/close', method: 'POST', body: { academicYear: Number(year) },
      success: `Đã chốt giờ năm học ${academicYearName(Number(year))}.`, onSuccess: endClosing,
    });
  }

  const page = workloads.data;
  const exportUrl = workloadsExportPath(query, currentYear);
  const station = (state: WorkloadState, amount: number) => ({
    key: state,
    label: workloadStates[state].label,
    amount,
    pressed: query.state === state,
    onChoose: () => change(query.state === state && query.overloaded === '' ? { state: '', overloaded: '' } : { state, overloaded: '' }),
  });
  return <>
    <ScreenMessages action={action} sources={[semesters, departments, workloads]} />
    {semesters.data && years.length === 0 && <NoYears />}
    {page?.year && <YearPanel year={page.year} mayClose={isDeanInPerson(active)} busy={action.busy || workloads.loading} onClose={() => setClosing(true)} />}
    {page && <StatusStrip label="Số giảng viên theo tình trạng giờ"
      stations={[station('BELOW', page.counts.below), station('MET', page.counts.met)]}
      alerts={[
        { ...station('INCOMPLETE', page.counts.incomplete), icon: 'alert', tone: 'warning' },
        ...(isDean ? [{
          key: 'overloaded',
          label: 'Vượt 150%',
          amount: page.counts.overloaded ?? 0,
          icon: 'alert' as const,
          tone: 'danger' as const,
          pressed: query.overloaded === 'true',
          onChoose: () => change(query.overloaded === 'true' ? { overloaded: '' } : { overloaded: 'true', state: '' }),
        }] : []),
      ]} />}
    {years.length > 0 && <FilterBar label="Bộ lọc giờ cả năm" total={page?.total} noun={noun} active={hasFilters(query)} onClear={clearFilters}>
      <SearchFilter label="Tìm giảng viên" placeholder="Tên hoặc mã cán bộ" value={searchText} onChange={setSearchText} />
      <YearFilter years={years} value={year} onChange={chosen => change({ year: chosen })} />
      {isDean && <DepartmentFilter departments={departments.data ?? []} facultyId={active.facultyId} value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
    </FilterBar>}
    {canExportWorkloads(active.role) && exportUrl !== null && <div className="workspace-actions">
      <ExportButton path={exportUrl} fallbackName={`gio-ca-nam-${year}.xlsx`} />
    </div>}
    {page && <section className="workspace-panel" aria-label="Danh sách giờ của giảng viên" aria-busy={workloads.loading}>
      {page.items.length > 0
        ? <>
          {isDean ? <WorkloadsTable rows={page.items} /> : <MissingHoursTable rows={page.items} />}
          <Pager data={page} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">{hasFilters(query) ? 'Không có giảng viên nào khớp bộ lọc.' : 'Chưa có giảng viên nào trong năm học này.'}</p>}
    </section>}
    {!page && years.length > 0 && workloads.error === '' && <LoadingPanel />}
    {closing && <ConfirmDialog heading={`Chốt giờ năm học ${academicYearName(Number(year))}`} confirmLabel="Chốt năm học" error={action.error} busy={action.busy}
      onConfirm={closeYear} onClose={action.error ? endClosing : () => setClosing(false)}>
      <p>FMS lưu lại giờ của mọi giảng viên trong Khoa. Sau khi chốt, hệ số, phân công, khóa luận và công trình của năm này không sửa được nữa.</p>
      <p><strong>Không thể mở lại năm học đã chốt.</strong></p>
    </ConfirmDialog>}
  </>;
}

function YearPanel({ year: { closedAt, closedBy, problems }, mayClose, busy, onClose }: { year: YearState; mayClose: boolean; busy: boolean; onClose: () => void }) {
  if (closedAt) return <p className="workspace-notice tone-success rules-notice">{`${closedBy} đã chốt giờ năm học này lúc ${formatTime(closedAt)}. Các số dưới đây không thay đổi nữa.`}</p>;
  return <section className="workspace-panel year-panel" aria-label="Chốt năm học">
    <div>
      <h2>{problems.length > 0 ? 'Chưa chốt được năm học' : 'Năm học đã đủ điều kiện để chốt'}</h2>
      {problems.length > 0 && <ul>{problems.map(problem => <li key={problem}>{problem}</li>)}</ul>}
    </div>
    {mayClose && problems.length === 0 && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={onClose}>Chốt năm học</button>}
  </section>;
}
