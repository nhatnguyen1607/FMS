import { useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { changeFilters } from '../../shared/list-query';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { formatDay } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { studyStatusLabels, studyStatusOrder } from '../../shared/student-status';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { noAdvisedClassesText } from './advising-api';
import type { ClassRef, StudentResultsPage } from './advising-api';
import { emptyResultsQuery, hasActiveResultsFilters, resultsPath, toggleResultsGroup } from './advising-query';
import type { ResultsQuery, StudentStatusFilter } from './advising-query';
import { StudentLink, StudyStatusBadge, WarningLevelBadge } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';

const noun = 'sinh viên';

export function ResultsScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: ResultsQuery;
  onQueryChange: Dispatch<SetStateAction<ResultsQuery>>;
  onOpen: OpenAdvisingView;
}) {
  const semesters = useServerData<Semester[]>('/semesters');
  const classOptions = useServerData<ClassRef[]>('/advising/classes/options');
  const results = useServerData<StudentResultsPage>(resultsPath(query));

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ResultsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(results, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyResultsQuery);
  }

  const data = results.data;
  const filtered = hasActiveResultsFilters(query);
  const effectiveSemesterId = query.semesterId || data?.semester?.id || '';
  const noClasses = active.role === 'Lecturer' && classOptions.data?.length === 0;

  return <>
    <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, classOptions, results]} />
    {data && <StatusStrip
      label="Số sinh viên theo tình trạng học tập"
      stations={[
        {
          key: 'students',
          label: 'Sinh viên',
          amount: data.counts.students,
          pressed: query.warned === '' && query.failed === '',
          onChoose: () => change({ warned: '', failed: '' }),
        },
        {
          key: 'failed',
          label: 'Có học phần trượt',
          amount: data.counts.failed,
          pressed: query.failed === 'true',
          onChoose: () => change(toggleResultsGroup(query, { failed: 'true' })),
        },
      ]}
      alerts={[{
        key: 'warned',
        icon: 'alert',
        tone: 'danger',
        label: 'Bị cảnh báo',
        amount: data.counts.warned,
        pressed: query.warned === 'true',
        onChoose: () => change(toggleResultsGroup(query, { warned: 'true' })),
      }]} />}
    <FilterBar label="Bộ lọc kết quả học tập" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
      <SearchFilter label="Tìm sinh viên" placeholder="Tên hoặc mã sinh viên" value={searchText} onChange={setSearchText} />
      <SemesterFilter
        semesters={semesters.data ?? []}
        value={effectiveSemesterId}
        onChange={semesterId => change({ semesterId })} />
      <label>Lớp
        <select value={query.classId} onChange={event => change({ classId: event.target.value })}>
          <option value="">Tất cả lớp</option>
          {(classOptions.data ?? []).map(item => (
            <option value={item.id} key={item.id}>Lớp {item.code}</option>
          ))}
        </select>
      </label>
      <label>Tình trạng
        <select value={query.status} onChange={event => change({ status: event.target.value as StudentStatusFilter })}>
          {studyStatusOrder.map(status => (
            <option value={status} key={status}>{studyStatusLabels[status]}</option>
          ))}
          <option value="ALL">Tất cả</option>
        </select>
      </label>
    </FilterBar>
    {data ? <section className="workspace-panel" aria-label="Danh sách kết quả học tập" aria-busy={results.loading}>
      {data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng kết quả học tập sinh viên">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Sinh viên</th>
                <th scope="col">Lớp</th>
                <th scope="col" className="workspace-num">Điểm trung bình</th>
                <th scope="col" className="workspace-num">Tín chỉ đạt</th>
                <th scope="col">Cảnh báo</th>
                <th scope="col" className="workspace-num">Học phần trượt</th>
                <th scope="col">Tư vấn gần nhất</th>
              </tr></thead>
              <tbody>{data.items.map(student => (
                <tr key={student.id}>
                  <th scope="row">
                    <span className="advising-inline-badge">
                      <StudentLink id={student.id} onOpen={onOpen}>{nameWithCode(student.name, student.code)}</StudentLink>
                      {student.status !== 'STUDYING' && <StudyStatusBadge status={student.status} />}
                    </span>
                  </th>
                  <td data-label="Lớp">{student.class ? `Lớp ${student.class.code}` : <span className="workspace-muted">—</span>}</td>
                  <td data-label="Điểm trung bình" className="workspace-num">
                    {student.averageScore === null ? <span className="workspace-muted">Chưa có</span> : formatNumber(student.averageScore)}
                  </td>
                  <td data-label="Tín chỉ đạt" className="workspace-num">
                    {student.earnedCredits === null ? <span className="workspace-muted">Chưa có</span> : formatNumber(student.earnedCredits)}
                  </td>
                  <td data-label="Cảnh báo"><WarningLevelBadge level={student.warningLevel} /></td>
                  <td data-label="Học phần trượt" className="workspace-num">{formatNumber(student.failedCourses)}</td>
                  <td data-label="Tư vấn gần nhất" className="workspace-tabular">
                    {student.lastCounselledOn ? formatDay(student.lastCounselledOn) : <span className="workspace-muted">Chưa có</span>}
                  </td>
                </tr>
              ))}</tbody>
            </table>
          </div>
          <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có sinh viên nào khớp bộ lọc.'
            : noClasses
              ? noAdvisedClassesText
              : 'Chưa có dữ liệu kết quả học tập trong phạm vi của bạn.'}
        </p>}
    </section> : results.error === '' && <LoadingPanel />}
  </>;
}
