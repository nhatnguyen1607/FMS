import { useCallback, useState } from 'react';
import type { Dispatch, FormEvent, SetStateAction } from 'react';
import { AppLink } from '../../shared/AppLink';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { changeFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { OtherSemesters } from '../../shared/OtherSemesters';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { currentSemester, formatDay, semesterName, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { useLastPage } from '../../shared/use-list-controls';
import { emptyPlansQuery, plansPath } from './plans-query';
import type { PlansQuery } from './plans-query';
import { teachingAddress } from './teaching-address';
import { planStatuses } from './teaching-api';
import type { CourseOptions, PlanPage, PlanStatus, PlanSummary, PlanTotals } from './teaching-api';
import { PlanHours, PlanStatusBadge } from './TeachingParts';

const plansNoun = 'bản phân công';

export function PlansScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: PlansQuery;
  onQueryChange: Dispatch<SetStateAction<PlansQuery>>;
  onOpen: (planId: string) => void;
}) {
  const isAdmin = active.role === 'Admin';
  const semesters = useServerData<Semester[]>('/semesters');
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);
  const options = useServerData<CourseOptions>('/courses/options');
  const current = currentSemester(semesters.data ?? [], todayText());
  const plans = useServerData<PlanPage>(semesters.data ? plansPath(query, current?.id) : null);
  const action = useAction();
  const [opening, setOpening] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  useLastPage(plans, query.page, showPage);
  const change = (changes: Partial<PlansQuery>) => onQueryChange(old => changeFilters(old, changes));
  const filterActive = query.semesterId !== null || query.facultyId !== '' || query.departmentId !== '' || query.status !== '' || query.overdue !== '';

  function openTerm(semesterId: string) {
    void action.run({
      path: '/teaching-plans/open', method: 'POST', body: { semesterId },
      success: 'Đã mở kỳ phân công. Mỗi Bộ môn có một bản nháp và Trưởng Bộ môn đã được thông báo.',
      onSuccess: () => { setOpening(false); change({ ...emptyPlansQuery, semesterId }); plans.reload(); },
    });
  }

  return <>
    <ScreenMessages action={action} sources={[semesters, faculties, options, plans]} />
    {semesters.data && options.data && <>
      <FilterBar label="Bộ lọc bản phân công" total={plans.data?.total} noun={plansNoun} active={filterActive} onClear={() => onQueryChange(emptyPlansQuery)}>
        <SemesterFilter semesters={semesters.data} value={query.semesterId ?? current?.id ?? ''} allLabel="Tất cả học kỳ" onChange={semesterId => change({ semesterId })} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
        {active.role !== 'DepartmentHead' && <DepartmentFilter departments={options.data.departments} facultyId={isAdmin ? query.facultyId : active.facultyId}
          value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
        <label>Trạng thái
          <select value={query.status} onChange={event => change({ status: event.target.value as '' | PlanStatus, overdue: '' })}>
            <option value="">Tất cả trạng thái</option>
            {Object.entries(planStatuses).map(([id, { label }]) => <option value={id} key={id}>{label}</option>)}
          </select>
        </label>
        <label className="workspace-check">
          <input
            type="checkbox"
            checked={query.overdue === 'true'}
            onChange={event => change(event.target.checked ? { overdue: 'true', status: '' } : { overdue: '' })} />
          <span>Chờ quá 48 giờ</span>
        </label>
      </FilterBar>
      {active.role === 'Secretary' && semesters.data.length > 0 && (opening
        ? <OpenTermForm semesters={semesters.data} initialId={query.semesterId || current?.id || ''} busy={action.busy} onSubmit={openTerm} onCancel={() => setOpening(false)} />
        : <div className="workspace-actions">
          <button className="workspace-button workspace-primary" type="button" onClick={() => setOpening(true)}><Icon name="calendar" size={18} />Mở kỳ phân công</button>
        </div>)}
    </>}
    {plans.data && <section className="workspace-panel" aria-label="Danh sách bản phân công" aria-busy={plans.loading}>
      {plans.data.items.length > 0
        ? <>
          <PlansTable plans={plans.data.items} showFaculty={isAdmin} onOpen={onOpen} />
          <Pager data={plans.data} page={query.page} noun={plansNoun} onPageChange={showPage} />
        </>
        : <>
          <p className="workspace-empty">{semesters.data?.length === 0
            ? 'Chưa nhận được dữ liệu học kỳ từ Phòng Đào tạo.'
            : active.role === 'Secretary'
            ? 'Chưa có bản phân công nào khớp bộ lọc. Chọn Mở kỳ phân công để tạo bản nháp cho mỗi Bộ môn từ dữ liệu lớp của Phòng Đào tạo.'
            : 'Chưa có bản phân công nào khớp bộ lọc. Giáo vụ Khoa mở kỳ phân công trước khi các Bộ môn gán giảng viên.'}</p>
          {query.semesterId !== '' && <OtherSemesters path={plansPath({ ...query, semesterId: '', page: 1 }, undefined)} noun={plansNoun} onShow={() => change({ semesterId: '' })} />}
        </>}
    </section>}
    {!plans.data && plans.error === '' && <LoadingPanel />}
  </>;
}

function OpenTermForm({ semesters, initialId, busy, onSubmit, onCancel }: {
  semesters: Semester[]; initialId: string; busy: boolean; onSubmit: (semesterId: string) => void; onCancel: () => void;
}) {
  const [semesterId, setSemesterId] = useState(initialId);
  const semester = semesters.find(({ id }) => id === semesterId);

  function submit(event: FormEvent) {
    event.preventDefault();
    onSubmit(semesterId);
  }

  return <form className="workspace-panel workspace-form teaching-open-term" onSubmit={submit}>
    <h2>Mở kỳ phân công</h2>
    <div className="workspace-form-grid">
      <SemesterFilter semesters={semesters} value={semesterId} onChange={setSemesterId} />
      {semester && <p className="workspace-hint">Từ {formatDay(semester.startsOn)} đến {formatDay(semester.endsOn)}. Mỗi Bộ môn chưa có bản phân công sẽ nhận một bản nháp.</p>}
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy || !semester}>Mở kỳ</button>
      <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}

function PlansTable({ plans, showFaculty, onOpen }: { plans: PlanSummary[]; showFaculty: boolean; onOpen: (planId: string) => void }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách bản phân công">
    <table className="workspace-table workspace-stack-table plans-table">
      <thead><tr>
        <th scope="col">Bộ môn</th>
        {showFaculty && <th scope="col">Khoa</th>}
        <th scope="col">Học kỳ</th>
        <th scope="col">Trạng thái</th>
        <th scope="col">Lớp đã gán</th>
        <th scope="col" className="workspace-num">{roleLabels.Lecturer}</th>
        <th scope="col" className="workspace-num">Tổng giờ quy đổi</th>
        <th scope="col">Cảnh báo</th>
      </tr></thead>
      <tbody>{plans.map(({ plan, totals }) => <tr key={plan.id}>
        <th scope="row">
          <span className="record-name"><span className="entity-icon"><Icon name="branches" size={19} /></span>
            <AppLink href={teachingAddress({ area: 'plans', planId: plan.id })} onFollow={() => onOpen(plan.id)}>{plan.departmentName}</AppLink></span>
        </th>
        {showFaculty && <td data-label="Khoa">{plan.facultyName}</td>}
        <td data-label="Học kỳ">{semesterName(plan.semesterCode)}</td>
        <td data-label="Trạng thái"><PlanStatusBadge status={plan.status} /></td>
        <td data-label="Lớp đã gán"><AssignedShare total={totals.sections} unassigned={totals.unassigned} /></td>
        <td data-label={roleLabels.Lecturer} className="workspace-num">{formatNumber(totals.lecturers)}</td>
        <td data-label="Tổng giờ quy đổi" className="workspace-num"><PlanHours totals={totals} /></td>
        <td data-label="Cảnh báo"><PlanWarnings totals={totals} /></td>
      </tr>)}</tbody>
    </table>
  </div>;
}

function PlanWarnings({ totals: { warnings, schoolChanges } }: { totals: PlanTotals }) {
  if (warnings === 0 && schoolChanges === 0) return <span className="workspace-muted">Không có</span>;
  return <div className="badge-list">
    {warnings > 0 && <StatusBadge tone="warning">{formatNumber(warnings)} cảnh báo</StatusBadge>}
    {schoolChanges > 0 && <StatusBadge tone="warning">{formatNumber(schoolChanges)} lớp đổi dữ liệu</StatusBadge>}
  </div>;
}

function AssignedShare({ total, unassigned }: { total: number; unassigned: number }) {
  if (total === 0) return <span className="workspace-muted">Chưa có lớp</span>;
  const assigned = total - unassigned;
  return <span className={`assigned-share${unassigned === 0 ? ' is-complete' : ''}`}>
    <span className="assigned-share-text">{formatNumber(assigned)}/{formatNumber(total)}</span>
    <progress value={assigned} max={total} aria-label={`${assigned} trên ${total} lớp đã có giảng viên`} />
  </span>;
}
