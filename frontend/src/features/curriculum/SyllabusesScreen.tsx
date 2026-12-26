import { useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ExportButton } from '../../shared/ExportButton';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { StatusStrip } from '../../shared/StatusStrip';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canExportSyllabuses } from './curriculum-access';
import { syllabusStatuses } from './curriculum-api';
import type { CoursePage, CourseSummary, SyllabusStatus } from './curriculum-api';
import { RecordLink, SyllabusStatusBadge } from './CurriculumParts';
import type { OpenView } from './CurriculumParts';
import { emptySyllabusesQuery, syllabusesExportPath, syllabusesPath } from './syllabuses-query';
import type { SyllabusesQuery } from './syllabuses-query';

const noun = 'học phần';
const stations = ['NONE', 'DRAFT', 'HEAD_REVIEW', 'VICE_DEAN_REVIEW', 'DEAN_REVIEW', 'APPROVED'] as const satisfies SyllabusStatus[];

type Options = { departments: { id: string; name: string; facultyId: string }[] };

export function SyllabusesScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment; query: SyllabusesQuery; onQueryChange: Dispatch<SetStateAction<SyllabusesQuery>>; onOpen: OpenView;
}) {
  const isAdmin = active.role === 'Admin';
  const choosesDepartment = active.role !== 'DepartmentHead' && active.role !== 'Lecturer';
  const courses = useServerData<CoursePage>(syllabusesPath(query));
  const options = useServerData<Options>(choosesDepartment ? '/courses/options' : null);
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<SyllabusesQuery>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(courses, query.page, showPage);

  const group = (status: SyllabusStatus, counts: CoursePage['counts']) => ({
    key: status, label: syllabusStatuses[status].label, amount: counts[status], pressed: query.status === status,
    onChoose: () => change({ status: query.status === status ? '' : status }),
  });

  return <>
    <SourceErrors sources={[courses, options, faculties]} />
    {courses.data && <StatusStrip label="Số học phần theo trạng thái của bản đề cương mới nhất" stations={stations.map(status => group(status, courses.data!.counts))}
      alerts={[{ ...group('RETURNED', courses.data.counts), icon: 'alert', tone: 'danger' }]} />}
    <FilterBar label="Bộ lọc đề cương" total={courses.data?.total} noun={noun} active={hasActiveFilters(query)}
      onClear={() => { setSearchText(''); onQueryChange(emptySyllabusesQuery); }}>
      <SearchFilter label="Tìm học phần" placeholder="Mã hoặc tên học phần" value={searchText} onChange={setSearchText} />
      {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
      {choosesDepartment && <DepartmentFilter departments={options.data?.departments ?? []} facultyId={isAdmin ? query.facultyId : active.facultyId}
        value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
    </FilterBar>
    {canExportSyllabuses(active.role) && <div className="workspace-actions">
      <ExportButton path={syllabusesExportPath(query)} fallbackName="de-cuong.xlsx" />
    </div>}
    {courses.data ? <section className="workspace-panel" aria-label="Danh sách đề cương" aria-busy={courses.loading}>
      {courses.data.items.length > 0 ? <>
        <SyllabusesTable courses={courses.data.items} showFaculty={isAdmin} onOpen={onOpen} />
        <Pager data={courses.data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : <p className="workspace-empty">{describeEmptyList(active, hasActiveFilters(query))}</p>}
    </section> : courses.loading && <LoadingPanel />}
  </>;
}

function describeEmptyList({ role }: Assignment, filtered: boolean): string {
  if (filtered) return 'Không có học phần nào khớp bộ lọc.';
  return role === 'Lecturer' ? 'Bạn chưa được phân công dạy học phần nào trong bản phân công đã duyệt.' : 'Chưa nhận được dữ liệu học phần từ Phòng Đào tạo.';
}

function SyllabusesTable({ courses, showFaculty, onOpen }: { courses: readonly CourseSummary[]; showFaculty: boolean; onOpen: OpenView }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng đề cương học phần">
    <table className="workspace-table workspace-stack-table">
      <thead><tr>
        <th scope="col">Học phần</th><th scope="col">Bộ môn</th>{showFaculty && <th scope="col">Khoa</th>}<th scope="col">Đang áp dụng</th><th scope="col">Bản mới nhất</th>
      </tr></thead>
      <tbody>{courses.map(course => <tr key={course.id}>
        <th scope="row"><RecordLink view={{ area: 'syllabuses', id: course.id }} onOpen={onOpen}>{course.name}</RecordLink><span className="record-code">{course.code}</span></th>
        <td data-label="Bộ môn">{course.departmentName}</td>
        {showFaculty && <td data-label="Khoa">{course.facultyName}</td>}
        <td data-label="Đang áp dụng">{course.approvedVersion === null || course.approvedAt === null ? <span className="workspace-muted">Chưa có</span>
          : <div>Phiên bản {course.approvedVersion}<span className="record-code">Duyệt {formatTime(course.approvedAt)}</span></div>}</td>
        <td data-label="Bản mới nhất"><div className="badge-list">
          <SyllabusStatusBadge status={course.status} />
          {course.isOutdated && <StatusBadge tone="warning">PLO đã đổi</StatusBadge>}
        </div></td>
      </tr>)}</tbody>
    </table>
  </div>;
}
