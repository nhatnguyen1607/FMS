import { useCallback, useEffect } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ExportButton } from '../../shared/ExportButton';
import { changeFilters, dropDeletedPlaces, hasActiveFilters } from '../../shared/list-query';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { Session } from '../../shared/session';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canExportLecturers } from './lecturer-access';
import { lecturersNoun } from './lecturers-api';
import type { DepartmentChoice, FacultyChoice, LecturerPage } from './lecturers-api';
import { emptyLecturersQuery, lecturersExportPath, lecturersPath } from './lecturers-query';
import type { LecturerFilterValues, LecturersQuery } from './lecturers-query';
import { LecturersFilters } from './LecturersFilters';
import { LecturersTable } from './LecturersTable';

const noFaculties: FacultyChoice[] = [];

export function LecturersScreen({ session, query, onQueryChange, onOpen }: {
  session: Session;
  query: LecturersQuery;
  onQueryChange: Dispatch<SetStateAction<LecturersQuery>>;
  onOpen: (lecturerId: string) => void;
}) {
  const isAdmin = session.activeAssignment.role === 'Admin';
  const faculties = useServerData<FacultyChoice[]>(isAdmin ? '/faculties' : null);
  const departments = useServerData<DepartmentChoice[]>('/lecturers/departments');
  const lecturers = useServerData<LecturerPage>(lecturersPath(query));

  const applySearch = useCallback((search: string) => onQueryChange(current => changeFilters(current, { search })), [onQueryChange]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  const showPage = useCallback((page: number) => onQueryChange(current => ({ ...current, page })), [onQueryChange]);
  useLastPage(lecturers, query.page, showPage);

  const knownFaculties = isAdmin ? faculties.data : noFaculties;
  const knownDepartments = departments.data;
  useEffect(() => {
    if (knownFaculties && knownDepartments) onQueryChange(current => dropDeletedPlaces(current, knownFaculties, knownDepartments));
  }, [knownFaculties, knownDepartments, onQueryChange]);

  const sources = [faculties, departments, lecturers];
  const waiting = sources.some(source => source.loading && !source.data);

  function updateFilters(changes: Partial<LecturerFilterValues>) {
    onQueryChange(current => changeFilters(current, changes));
  }

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyLecturersQuery);
  }

  return <>
    <SourceErrors sources={sources} />
    {knownFaculties && knownDepartments && <>
      <LecturersFilters session={session} faculties={knownFaculties} departments={knownDepartments}
        query={query} searchText={searchText} total={lecturers.data?.total}
        onSearchTextChange={setSearchText} onChange={updateFilters} onClear={clearFilters} />
      {canExportLecturers(session.activeAssignment.role) && <div className="workspace-actions">
        <ExportButton path={lecturersExportPath(query)} fallbackName="giang-vien.xlsx" />
      </div>}
      {lecturers.data && <section className="workspace-panel" aria-label="Danh sách giảng viên" aria-busy={lecturers.loading}>
        {lecturers.data.items.length > 0
          ? <>
            <LecturersTable lecturers={lecturers.data.items} onOpen={onOpen} />
            <Pager data={lecturers.data} page={query.page} noun={lecturersNoun} onPageChange={showPage} />
          </>
          : <p className="workspace-empty">{describeEmptyList(lecturers.data.total, hasActiveFilters(query))}</p>}
      </section>}
    </>}
    {waiting && <LoadingPanel />}
  </>;
}

function describeEmptyList(total: number, filterActive: boolean): string {
  if (total > 0) return 'Đang mở trang cuối của danh sách…';
  if (filterActive) return 'Không có giảng viên phù hợp với bộ lọc hiện tại. Hãy thử đổi từ khóa hoặc xóa bộ lọc.';
  return 'Chưa có giảng viên nào trong phạm vi này. Giảng viên xuất hiện ở đây sau khi FMS nhận dữ liệu của nhà trường và Admin IT cấp quyền.';
}
