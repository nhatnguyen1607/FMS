import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { StatusStrip } from '../../shared/StatusStrip';
import { studentResearchStateLabels } from '../../shared/student-research-words';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { YearFilter } from '../../shared/YearFilter';
import { ProjectForm } from './ProjectForm';
import {
  canDecideProjects,
  canFilterByFaculty,
  canFilterProjectsByDepartment,
  canFilterProjectsByMine,
  canRegisterProject,
} from './student-research-access';
import type { DepartmentOption, NamedRef, StudentProjectPage } from './student-research-api';
import { emptyProjectsQuery, projectsPath, toggleProjectGroup } from './student-research-query';
import type { ProjectsQuery } from './student-research-query';
import { ProjectLink, OwnTurnBadge, StudentResearchStateBadge } from './StudentResearchParts';
import type { OpenStudentResearchView } from './StudentResearchParts';

const noun = 'đề tài';

export function ProjectsScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: ProjectsQuery;
  onQueryChange: Dispatch<SetStateAction<ProjectsQuery>>;
  onOpen: OpenStudentResearchView;
}) {
  const isAdmin = canFilterByFaculty(active);
  const mayRegister = canRegisterProject(active);
  const mayFilterMine = canFilterProjectsByMine(active);
  const choosesDepartment = canFilterProjectsByDepartment(active);

  const projects = useServerData<StudentProjectPage>(projectsPath(query));
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const departments = useServerData<DepartmentOption[]>(choosesDepartment ? '/student-projects/departments' : null);
  const action = useAction();
  const [creating, setCreating] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<ProjectsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(projects, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyProjectsQuery);
  }

  function finishCreating() {
    setCreating(false);
    clearFilters();
    projects.reload();
  }

  const data = projects.data;
  const filtered = hasActiveFilters(query);
  const visibleAction = creating ? { notice: action.notice, error: '' } : action;

  return <>
    <ScreenMessages action={visibleAction} sources={[faculties, departments, projects]} />
    {data && <StatusStrip
      label="Số đề tài sinh viên nghiên cứu theo trạng thái"
      stations={[
        {
          key: 'WAITING',
          label: 'Chờ duyệt',
          amount: data.counts.waiting,
          pressed: query.state === 'WAITING' && query.overdue === '',
          onChoose: () => change({ ...toggleProjectGroup(query, { state: 'WAITING' }), waiting: '' }),
        },
        {
          key: 'IN_PROGRESS',
          label: studentResearchStateLabels.IN_PROGRESS,
          amount: data.counts.inProgress,
          pressed: query.state === 'IN_PROGRESS' && query.overdue === '',
          onChoose: () => change({ ...toggleProjectGroup(query, { state: 'IN_PROGRESS' }), waiting: '' }),
        },
        {
          key: 'SUBMITTED',
          label: studentResearchStateLabels.SUBMITTED,
          amount: data.counts.submitted,
          pressed: query.state === 'SUBMITTED' && query.overdue === '',
          onChoose: () => change({ ...toggleProjectGroup(query, { state: 'SUBMITTED' }), waiting: '' }),
        },
        {
          key: 'FINISHED',
          label: 'Đã nghiệm thu',
          amount: data.counts.finished,
          pressed: query.state === 'FINISHED' && query.overdue === '',
          onChoose: () => change({ ...toggleProjectGroup(query, { state: 'FINISHED' }), waiting: '' }),
        },
      ]}
      alerts={[
        {
          key: 'overdue',
          icon: 'clock',
          tone: 'danger',
          label: 'Quá hạn',
          amount: data.counts.overdue,
          pressed: query.overdue === 'true',
          onChoose: () => change({ ...toggleProjectGroup(query, { overdue: 'true' }), waiting: '' }),
        },
        {
          key: 'RETURNED',
          icon: 'alert',
          tone: 'danger',
          label: studentResearchStateLabels.RETURNED,
          amount: data.counts.returned,
          pressed: query.state === 'RETURNED' && query.overdue === '',
          onChoose: () => change({ ...toggleProjectGroup(query, { state: 'RETURNED' }), waiting: '' }),
        },
      ]} />}

    <div className="sr-projects-toolbar">
      <FilterBar label="Bộ lọc đề tài sinh viên nghiên cứu" total={data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm đề tài" placeholder="Tên đề tài, giảng viên, sinh viên hoặc mã" value={searchText} onChange={setSearchText} />
        <YearFilter years={data?.years ?? []} value={query.academicYear} allLabel="Tất cả năm học" onChange={academicYear => change({ academicYear })} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
        {choosesDepartment && <DepartmentFilter
          departments={departments.data ?? []}
          facultyId={isAdmin ? query.facultyId : active.facultyId}
          value={query.departmentId}
          onChange={departmentId => change({ departmentId })} />}
        {mayFilterMine && (
          <label className="workspace-check">
            <input
              type="checkbox"
              checked={query.mine === 'true'}
              onChange={event => change({ mine: event.target.checked ? 'true' : '' })} />
            <span>Chỉ đề tài của tôi</span>
          </label>
        )}
        {(canDecideProjects(active) || query.waiting === 'true') && (
          <label className="workspace-check">
            <input
              type="checkbox"
              checked={query.waiting === 'true'}
              onChange={event => change(event.target.checked ? { waiting: 'true', state: '', overdue: '' } : { waiting: '' })} />
            <span>Chờ tôi xử lý</span>
          </label>
        )}
      </FilterBar>
    </div>

    {!creating && mayRegister && (
      <div className="workspace-actions">
        <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
          <Icon name="research" size={18} />Đăng ký đề tài
        </button>
      </div>
    )}

    {creating && <ProjectForm mode="create" action={action} onDone={finishCreating} onCancel={() => setCreating(false)} />}

    {data ? <section className="workspace-panel" aria-label="Danh sách đề tài sinh viên nghiên cứu" aria-busy={projects.loading}>
      {data.items.length > 0 ? <>
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng đề tài sinh viên nghiên cứu">
          <table className="workspace-table workspace-stack-table sr-table">
            <thead><tr>
              <th scope="col">Đề tài</th>
              <th scope="col">Giảng viên hướng dẫn</th>
              <th scope="col">Trưởng nhóm</th>
              <th scope="col">Hạn nghiệm thu</th>
              <th scope="col">Trạng thái</th>
            </tr></thead>
            <tbody>{data.items.map(item => <tr key={item.id}>
              <th scope="row">
                <ProjectLink id={item.id} onOpen={onOpen}>{item.title}</ProjectLink>
              </th>
              <td data-label="Giảng viên hướng dẫn">
                {item.supervisor.name}
                {item.department && <span className="record-subtext">{item.department.name}</span>}
              </td>
              <td data-label="Trưởng nhóm">
                {nameWithCode(item.leader.name, item.leader.code)}
                <span className="record-subtext workspace-tabular">{formatNumber(item.memberCount)} thành viên</span>
              </td>
              <td data-label="Hạn nghiệm thu">
                <span className="sr-due workspace-tabular">
                  {formatDay(item.dueOn)}
                  {item.overdue && <StatusBadge tone="danger">Quá hạn</StatusBadge>}
                </span>
              </td>
              <td data-label="Trạng thái">
                <div className="badge-list">
                  <StudentResearchStateBadge state={item.state} />
                  {item.mayDecide && <OwnTurnBadge state={item.state} />}
                </div>
              </td>
            </tr>)}</tbody>
          </table>
        </div>
        <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : (
        <p className="workspace-empty">
          {filtered
            ? 'Không có đề tài nào khớp bộ lọc.'
            : mayRegister
              ? 'Chưa có đề tài sinh viên nghiên cứu nào. Chọn Đăng ký đề tài để tạo đề tài đầu tiên.'
              : 'Chưa có đề tài sinh viên nghiên cứu nào trong phạm vi của bạn.'}
        </p>
      )}
    </section> : projects.error === '' && <LoadingPanel />}
  </>;
}
