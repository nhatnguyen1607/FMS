import { useCallback } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { changeFilters, hasActiveFilters, listPath } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { missingValue } from '../../shared/ProfileParts';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { coursesAddress } from './teaching-address';
import type { CourseOptions, CoursePage } from './teaching-api';

const emptyQuery = { search: '', facultyId: '', departmentId: '', page: 1 };
const coursesNoun = 'học phần';

export function CoursesScreen({ active }: { active: Assignment }) {
  const isAdmin = active.role === 'Admin';
  const [query, setQuery] = useAddressQuery(coursesAddress, emptyQuery);
  const { page, ...filters } = query;
  const courses = useServerData<CoursePage>(listPath('/courses', filters, page));
  const options = useServerData<CourseOptions>('/courses/options');
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);

  const applySearch = useCallback((search: string) => setQuery(current => changeFilters(current, { search })), [setQuery]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  const showPage = useCallback((next: number) => setQuery(current => ({ ...current, page: next })), [setQuery]);
  useLastPage(courses, page, showPage);
  const change = (changes: Partial<typeof filters>) => setQuery(current => changeFilters(current, changes));

  return <>
    <SourceErrors sources={[courses, options, faculties]} />
    {options.data && <FilterBar label="Bộ lọc học phần" total={courses.data?.total} noun={coursesNoun} active={hasActiveFilters(query)}
      onClear={() => { setSearchText(''); setQuery(emptyQuery); }}>
      <SearchFilter label="Tìm học phần" placeholder="Mã hoặc tên học phần" value={searchText} onChange={setSearchText} />
      {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
      {active.role !== 'DepartmentHead' && <DepartmentFilter departments={options.data.departments} facultyId={isAdmin ? query.facultyId : active.facultyId}
        value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
    </FilterBar>}
    {courses.data && options.data ? <section className="workspace-panel" aria-label="Danh sách học phần" aria-busy={courses.loading}>
      {courses.data.items.length === 0
        ? <p className="workspace-empty">{hasActiveFilters(query) ? 'Không có học phần nào khớp bộ lọc.'
          : 'Chưa nhận được dữ liệu học phần từ Phòng Đào tạo.'}</p>
        : <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng học phần">
            <table className="workspace-table workspace-stack-table">
              <thead><tr>
                <th scope="col">Mã học phần</th><th scope="col">Tên học phần</th><th scope="col" className="workspace-num">Số tín chỉ</th>
                <th scope="col">Bộ môn</th>{isAdmin && <th scope="col">Khoa</th>}<th scope="col">Chuyên ngành</th>
              </tr></thead>
              <tbody>{courses.data.items.map(course => <tr key={course.id}>
                <th scope="row"><strong>{course.code}</strong></th>
                <td data-label="Tên học phần">{course.name}</td>
                <td data-label="Số tín chỉ" className="workspace-num">{course.credits}</td>
                <td data-label="Bộ môn">{course.departmentName}</td>
                {isAdmin && <td data-label="Khoa">{course.facultyName}</td>}
                <td data-label="Chuyên ngành">{course.majorName ?? <span className="workspace-muted">{missingValue}</span>}</td>
              </tr>)}</tbody>
            </table>
          </div>
          <Pager data={courses.data} page={page} noun={coursesNoun} onPageChange={showPage} />
        </>}
    </section> : (courses.loading || options.loading) && <LoadingPanel />}
  </>;
}
