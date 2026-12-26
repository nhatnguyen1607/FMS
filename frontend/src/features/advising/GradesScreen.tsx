import { useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canFilterGradesByDepartment } from './advising-access';
import { singleStudentGradeNotice } from './advising-api';
import type { GradesPage, NamedRef } from './advising-api';
import { emptyGradesQuery, gradesPath, toggleGradesHighFailure } from './advising-query';
import type { GradesQuery } from './advising-query';
import { CourseGradeLink, HighFailureBadge } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';

const noun = 'học phần';

export function GradesScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: GradesQuery;
  onQueryChange: Dispatch<SetStateAction<GradesQuery>>;
  onOpen: OpenAdvisingView;
}) {
  const filtersByDepartment = canFilterGradesByDepartment(active);
  const semesters = useServerData<Semester[]>('/semesters');
  const departments = useServerData<NamedRef[]>(filtersByDepartment ? '/advising/departments' : null);
  const grades = useServerData<GradesPage>(gradesPath(query));

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<GradesQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(grades, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyGradesQuery);
  }

  const data = grades.data;
  const filtered = hasActiveFilters(query);
  const effectiveSemesterId = query.semesterId || data?.semester?.id || '';

  return <>
    <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, departments, grades]} />
    {data && <StatusStrip
      label="Số học phần theo tỷ lệ trượt"
      stations={[{
        key: 'courses',
        label: 'Học phần',
        amount: data.counts.courses,
        pressed: query.highFailure === '',
        onChoose: () => change({ highFailure: '' }),
      }]}
      alerts={[{
        key: 'highFailure',
        icon: 'alert',
        tone: 'danger',
        label: 'Trượt trên 30%',
        amount: data.counts.highFailure,
        pressed: query.highFailure === 'true',
        onChoose: () => change({ highFailure: toggleGradesHighFailure(query) }),
      }]} />}
    <FilterBar label="Bộ lọc phổ điểm" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
      <SearchFilter label="Tìm học phần" placeholder="Mã hoặc tên học phần" value={searchText} onChange={setSearchText} />
      <SemesterFilter
        semesters={semesters.data ?? []}
        value={effectiveSemesterId}
        onChange={semesterId => change({ semesterId })} />
      {filtersByDepartment && (
        <label>Bộ môn
          <select value={query.departmentId} onChange={event => change({ departmentId: event.target.value })}>
            <option value="">Tất cả Bộ môn</option>
            {(departments.data ?? []).map(department => (
              <option value={department.id} key={department.id}>{department.name}</option>
            ))}
          </select>
        </label>
      )}
    </FilterBar>
    {data ? <section className="workspace-panel" aria-label="Danh sách phổ điểm học phần" aria-busy={grades.loading}>
      {data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng phổ điểm học phần">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Học phần</th>
                <th scope="col">Bộ môn</th>
                <th scope="col" className="workspace-num">Sinh viên</th>
                <th scope="col" className="workspace-num">Điểm trung bình</th>
                <th scope="col">Tỷ lệ trượt</th>
              </tr></thead>
              <tbody>{data.items.map(item => (
                <tr key={item.course.id}>
                  <th scope="row">
                    <CourseGradeLink
                      courseId={item.course.id}
                      semesterId={data.semester?.id ?? null}
                      onOpen={onOpen}>
                      {nameWithCode(item.course.name, item.course.code)}
                    </CourseGradeLink>
                  </th>
                  <td data-label="Bộ môn">{item.department.name}</td>
                  <td data-label="Sinh viên" className="workspace-num">{formatNumber(item.results)}</td>
                  <td data-label="Điểm trung bình" className="workspace-num">
                    {item.average === null
                      ? <span className="workspace-muted">{singleStudentGradeNotice}</span>
                      : formatNumber(item.average)}
                  </td>
                  <td data-label="Tỷ lệ trượt">
                    {item.failedPercent === null
                      ? <span className="workspace-muted">{singleStudentGradeNotice}</span>
                      : (
                        <span className="advising-inline-badge">
                          <span className="workspace-tabular">{formatNumber(item.failedPercent)}%</span>
                          <HighFailureBadge highFailure={item.highFailure} />
                        </span>
                      )}
                  </td>
                </tr>
              ))}</tbody>
            </table>
          </div>
          <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có học phần nào khớp bộ lọc.'
            : 'Chưa có dữ liệu điểm học phần trong phạm vi của bạn.'}
        </p>}
    </section> : grades.error === '' && <LoadingPanel />}
  </>;
}
