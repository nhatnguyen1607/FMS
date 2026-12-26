import { useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { semesterName } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { StatusStrip } from '../../shared/StatusStrip';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canFilterByFaculty, canSeeWarnings } from './advising-access';
import { formatCounselled, noAdvisedClassesText, warningsSemesterOf } from './advising-api';
import type { ClassesPage, NamedRef } from './advising-api';
import { classesPath, emptyClassesQuery, toggleClassesAdviser } from './advising-query';
import type { ClassesQuery } from './advising-query';
import { ClassLink, ClassWarningsValue } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';

const noun = 'lớp sinh viên';

export function ClassesScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: ClassesQuery;
  onQueryChange: Dispatch<SetStateAction<ClassesQuery>>;
  onOpen: OpenAdvisingView;
}) {
  const isAdmin = canFilterByFaculty(active);
  const maySeeWarnings = canSeeWarnings(active);
  const semesters = useServerData<Semester[]>('/semesters');
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const classes = useServerData<ClassesPage>(classesPath(query));

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ClassesQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(classes, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyClassesQuery);
  }

  const data = classes.data;
  const filtered = hasActiveFilters(query);
  const effectiveSemesterId = query.semesterId || data?.semester?.id || '';
  const warningSemester = data ? warningsSemesterOf(data.items) : null;
  const allWarningsMissing = Boolean(data && data.items.length > 0 && data.items.every(item => item.warningsMissing));

  return <>
    <ScreenMessages action={{ notice: '', error: '' }} sources={[semesters, faculties, classes]} />
    {data && <StatusStrip
      label="Số lớp sinh viên theo tình trạng"
      stations={[{
        key: 'withAdviser',
        label: 'Có cố vấn',
        amount: data.counts.withAdviser,
        pressed: query.withoutAdviser === 'false',
        onChoose: () => change({ withoutAdviser: toggleClassesAdviser(query, 'false'), warned: '' }),
      }]}
      alerts={[
        {
          key: 'withoutAdviser',
          icon: 'alert',
          tone: 'warning',
          label: 'Chưa có cố vấn',
          amount: data.counts.withoutAdviser,
          pressed: query.withoutAdviser === 'true',
          onChoose: () => change({ withoutAdviser: toggleClassesAdviser(query, 'true'), warned: '' }),
        },
        ...(maySeeWarnings ? [{
          key: 'warned',
          icon: 'alert' as const,
          tone: 'danger' as const,
          label: 'Có sinh viên bị cảnh báo',
          amount: data.counts.warnedClasses ?? 0,
          pressed: query.warned === 'true',
          onChoose: () => change(query.warned === 'true' ? { warned: '' } : { withoutAdviser: '', warned: 'true' }),
        }] : []),
      ]} />}
    <FilterBar label="Bộ lọc lớp sinh viên" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
      <SearchFilter label="Tìm lớp" placeholder="Mã lớp hoặc tên cố vấn" value={searchText} onChange={setSearchText} />
      <SemesterFilter
        semesters={semesters.data ?? []}
        value={effectiveSemesterId}
        onChange={semesterId => change({ semesterId })} />
      {isAdmin && <FacultyFilter
        faculties={faculties.data ?? []}
        value={query.facultyId}
        onChange={facultyId => change({ facultyId })} />}
    </FilterBar>
    {data ? <section className="workspace-panel" aria-label="Danh sách lớp sinh viên" aria-busy={classes.loading}>
      {data.items.length > 0
        ? <>
          {maySeeWarnings && (warningSemester ? (
            <p className="advising-table-note">
              Cảnh báo học vụ tính theo <strong>{semesterName(warningSemester.code)}</strong>.
            </p>
          ) : allWarningsMissing && (
            <p className="advising-table-note">Chưa nhận danh sách cảnh báo học vụ từ Phòng Đào tạo.</p>
          ))}
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách lớp sinh viên">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Lớp</th>
                {isAdmin && <th scope="col">Khoa</th>}
                <th scope="col">Cố vấn</th>
                <th scope="col" className="workspace-num">Sinh viên</th>
                <th scope="col" className="workspace-num">Buổi họp lớp</th>
                <th scope="col" className="workspace-num">Đã tư vấn</th>
                {maySeeWarnings && <th scope="col">Sinh viên bị cảnh báo</th>}
              </tr></thead>
              <tbody>{data.items.map(item => <tr key={item.id}>
                <th scope="row">
                  <ClassLink id={item.id} onOpen={onOpen}>{`Lớp ${item.code}`}</ClassLink>
                  <span className="record-subtext workspace-tabular">Khóa {item.cohort}</span>
                </th>
                {isAdmin && <td data-label="Khoa">{item.faculty.name}</td>}
                <td data-label="Cố vấn">
                  {item.adviser ? (
                    <>
                      <span>{item.adviser.name}</span>
                      {item.adviser.department && <span className="record-subtext">{item.adviser.department}</span>}
                    </>
                  ) : <StatusBadge tone="warning">Chưa có cố vấn</StatusBadge>}
                </td>
                <td data-label="Sinh viên" className="workspace-num">{formatNumber(item.studentCount)}</td>
                <td data-label="Buổi họp lớp" className="workspace-num">{formatNumber(item.meetings)}</td>
                <td data-label="Đã tư vấn" className="workspace-num">{formatCounselled(item.counselled, item.studentCount)}</td>
                {maySeeWarnings && (
                  <td data-label="Sinh viên bị cảnh báo">
                    <ClassWarningsValue warnings={item.warnings} warningsMissing={item.warningsMissing} />
                  </td>
                )}
              </tr>)}</tbody>
            </table>
          </div>
          <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có lớp sinh viên nào khớp bộ lọc.'
            : active.role === 'Lecturer'
              ? noAdvisedClassesText
              : 'Chưa có lớp sinh viên nào trong phạm vi của bạn.'}
        </p>}
    </section> : classes.error === '' && <LoadingPanel />}
  </>;
}
