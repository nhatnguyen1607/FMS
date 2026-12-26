import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ExportButton } from '../../shared/ExportButton';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { academicYears, currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { YearFilter } from '../../shared/YearFilter';
import { DeclareForm } from './DeclareForm';
import { OutputStrip } from './OutputStrip';
import { OutputsTable, OwnOutputsTable } from './OutputTables';
import { canDecideOutputs, canExportOutputs } from './research-access';
import { categories } from './research-api';
import type { Department, OutputPage } from './research-api';
import { emptyOutputsQuery, outputsExportPath, outputsPath } from './research-query';
import type { CategoryFilter, OutputsQuery } from './research-query';
import type { OpenView } from './ResearchParts';

const noun = 'công trình';

type ListProps = { active: Assignment; query: OutputsQuery; onQueryChange: Dispatch<SetStateAction<OutputsQuery>>; onOpen: OpenView };

/** The outputs of the person, where new ones are declared, or the outputs of everybody in the scope of the role. */
export function OutputsScreen({ area, active, query, onQueryChange, onOpen }: ListProps & { area: 'outputs' | 'my-research' }) {
  const isOwnList = area === 'my-research';
  const isAdmin = active.role === 'Admin';
  const choosesDepartment = !isOwnList && active.role !== 'DepartmentHead';
  const semesters = useServerData<Semester[]>('/semesters');
  const faculties = useServerData<{ id: string; name: string }[]>(!isOwnList && isAdmin ? '/faculties' : null);
  const departments = useServerData<Department[]>(choosesDepartment ? '/research-outputs/departments' : null);
  const outputs = useServerData<OutputPage>(outputsPath(query, isOwnList));
  const action = useAction();
  const [declaring, setDeclaring] = useState(false);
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
  }

  return <>
    <ScreenMessages action={action} sources={[semesters, faculties, departments, outputs]} />
    {outputs.data && <OutputStrip counts={outputs.data.counts} status={query.status} onChoose={status => change({ status, waiting: '' })} />}
    <FilterBar label="Bộ lọc công trình" total={outputs.data?.total} noun={noun} active={hasActiveFilters(query)} onClear={clearFilters}>
      <SearchFilter label="Tìm công trình" placeholder={isOwnList ? 'Tên công trình hoặc DOI' : 'Tên, DOI hoặc giảng viên'} value={searchText} onChange={setSearchText} />
      <YearFilter years={years} value={query.academicYear} allLabel="Tất cả năm học" onChange={academicYear => change({ academicYear })} />
      {!isOwnList && isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
      {choosesDepartment && <DepartmentFilter departments={departments.data ?? []} facultyId={isAdmin ? query.facultyId : active.facultyId}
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
    {outputs.data && <section className="workspace-panel" aria-label="Danh sách công trình" aria-busy={outputs.loading}>
      {outputs.data.items.length > 0
        ? <>
          {isOwnList ? <OwnOutputsTable outputs={outputs.data.items} onOpen={onOpen} /> : <OutputsTable outputs={outputs.data.items} showFaculty={isAdmin} onOpen={onOpen} />}
          <Pager data={outputs.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">{describeEmptyList(isOwnList, hasActiveFilters(query))}</p>}
    </section>}
    {!outputs.data && outputs.error === '' && <LoadingPanel />}
  </>;
}

function describeEmptyList(isOwnList: boolean, filtered: boolean): string {
  if (filtered) return 'Không có công trình nào khớp bộ lọc.';
  return isOwnList ? 'Bạn chưa có công trình nào. Chọn Kê khai công trình để thêm công trình đầu tiên.' : 'Chưa có công trình nào được kê khai.';
}
