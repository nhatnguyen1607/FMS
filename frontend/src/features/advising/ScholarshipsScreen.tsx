import { Fragment, useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { formatScore, groupScholarships, noAdvisedClassesText } from './advising-api';
import type { ClassRef, ScholarshipsPage } from './advising-api';
import { emptyScholarshipsQuery, scholarshipsPath } from './advising-query';
import type { ScholarshipsQuery } from './advising-query';
import { StudentLink } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';

const noun = 'sinh viên';

export function ScholarshipsScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: ScholarshipsQuery;
  onQueryChange: Dispatch<SetStateAction<ScholarshipsQuery>>;
  onOpen: OpenAdvisingView;
}) {
  const semesters = useServerData<Semester[]>('/semesters');
  const classOptions = useServerData<ClassRef[]>('/advising/classes/options');
  const scholarships = useServerData<ScholarshipsPage>(scholarshipsPath(query));

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ScholarshipsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(scholarships, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyScholarshipsQuery);
  }

  const data = scholarships.data;
  const filtered = hasActiveFilters(query);
  const effectiveSemesterId = query.semesterId || data?.semester?.id || '';
  const noClasses = active.role === 'Lecturer' && classOptions.data?.length === 0;
  const groups = data ? groupScholarships(data.items) : [];

  return <>
    <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, classOptions, scholarships]} />
    <div className="advising-toolbar">
      <FilterBar label="Bộ lọc danh sách học bổng" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm sinh viên" placeholder="Tên hoặc mã sinh viên" value={searchText} onChange={setSearchText} />
        <SemesterFilter
          semesters={semesters.data ?? []}
          value={effectiveSemesterId}
          onChange={semesterId => change({ semesterId, cohort: '', rank: '' })} />
        <label>Lớp
          <select value={query.classId} onChange={event => change({ classId: event.target.value })}>
            <option value="">Tất cả lớp</option>
            {(classOptions.data ?? []).map(item => (
              <option value={item.id} key={item.id}>Lớp {item.code}</option>
            ))}
          </select>
        </label>
        <label>Khóa
          <select value={query.cohort} onChange={event => change({ cohort: event.target.value })}>
            <option value="">Tất cả khóa</option>
            {(data?.choices.cohorts ?? []).map(cohort => (
              <option value={String(cohort)} key={cohort}>Khóa {cohort}</option>
            ))}
          </select>
        </label>
        <label>Xếp loại
          <select value={query.rank} onChange={event => change({ rank: event.target.value })}>
            <option value="">Tất cả xếp loại</option>
            {(data?.choices.ranks ?? []).map(rank => (
              <option value={rank} key={rank}>{rank}</option>
            ))}
          </select>
        </label>
      </FilterBar>
    </div>
    <p className="advising-quiet-note">Danh sách học bổng do đơn vị phụ trách quyết định, FMS chỉ hiển thị để tra cứu.</p>
    {data ? <section className="workspace-panel" aria-label="Danh sách học bổng" aria-busy={scholarships.loading}>
      {data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách học bổng">
            <table className="workspace-table workspace-stack-table advising-table advising-scholarships-table">
              <thead><tr>
                <th scope="col" className="workspace-num">TT</th>
                <th scope="col">Mã SV</th>
                <th scope="col">Họ và tên</th>
                <th scope="col">Lớp</th>
                <th scope="col" className="workspace-num">Điểm TBCHK (Thang 10)</th>
                <th scope="col" className="workspace-num">Điểm rèn luyện</th>
                <th scope="col">Xếp loại học bổng</th>
                <th scope="col">Ghi chú</th>
              </tr></thead>
              {groups.map(cohortGroup => (
                <Fragment key={cohortGroup.key}>
                  {cohortGroup.programs.map((programGroup, programIndex) => (
                    <tbody key={programGroup.key}>
                      {programIndex === 0 && (
                        <tr className="advising-group-row is-cohort">
                          <th scope="rowgroup" colSpan={8} className="workspace-tabular">Khóa {cohortGroup.cohort}</th>
                        </tr>
                      )}
                      <tr className="advising-group-row is-program">
                        <th scope="rowgroup" colSpan={8}>{programGroup.program}</th>
                      </tr>
                      {programGroup.items.map(item => (
                        <tr key={item.id}>
                          <td data-label="TT" className="workspace-num">{formatNumber(item.number)}</td>
                          <td data-label="Mã SV" className="workspace-tabular">{item.student.code}</td>
                          <th scope="row">
                            <StudentLink id={item.student.id} onOpen={onOpen}>{item.student.name}</StudentLink>
                          </th>
                          <td data-label="Lớp" className="workspace-tabular">{item.classCode}</td>
                          <td data-label="Điểm TBCHK (Thang 10)" className="workspace-num">{formatScore(item.averageScore)}</td>
                          <td data-label="Điểm rèn luyện" className="workspace-num">{formatNumber(item.conductScore)}</td>
                          <td data-label="Xếp loại học bổng">{item.rank}</td>
                          <td data-label="Ghi chú">{item.note ?? <span className="workspace-muted">—</span>}</td>
                        </tr>
                      ))}
                    </tbody>
                  ))}
                </Fragment>
              ))}
            </table>
          </div>
          <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {noClasses
            ? noAdvisedClassesText
            : data.counts.students === 0
              ? 'Chưa nhận danh sách học bổng.'
              : 'Không có sinh viên nào khớp bộ lọc.'}
        </p>}
    </section> : scholarships.error === '' && <LoadingPanel />}
  </>;
}
