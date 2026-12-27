import { useCallback, useEffect, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { ExportButton } from '../../shared/ExportButton';
import { Icon } from '../../shared/Icons';
import { changeFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { OtherSemesters } from '../../shared/OtherSemesters';
import type { Role } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { currentSemester, formatDay, semesterName, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { DeadlinesForm } from './DeadlinesForm';
import { MilestoneStrip } from './MilestoneStrip';
import { RegisterForm } from './RegisterForm';
import { describeProgress, thesisStatuses } from './theses-api';
import type { ThesisOptions, ThesisPage, ThesisStatus, ThesisSummary } from './theses-api';
import { emptyThesesQuery, everyGroup, hasFilters, hidesPartOfSemester, thesesExportPath, thesesPath } from './theses-query';
import type { ThesesQuery } from './theses-query';
import { canExportTheses, canRegister } from './thesis-access';
import type { ThesisView } from './thesis-address';
import { MilestoneTrack, PlagiarismRate, RecordLink } from './ThesisParts';

const noun = 'khóa luận';

export function ThesesScreen({ initialNotice, onNoticeTaken, active, query, onQueryChange, onOpen }: {
  initialNotice: string;
  onNoticeTaken: () => void;
  active: Assignment;
  query: ThesesQuery;
  onQueryChange: Dispatch<SetStateAction<ThesesQuery>>;
  onOpen: (view: ThesisView) => void;
}) {
  const isAdmin = active.role === 'Admin';
  const semesters = useServerData<Semester[]>('/semesters');
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);
  const options = useServerData<ThesisOptions>('/theses/options');
  const current = currentSemester(semesters.data ?? [], todayText());
  const theses = useServerData<ThesisPage>(semesters.data ? thesesPath(query, current?.id) : null);
  const action = useAction();
  const [arrivalNotice] = useState(initialNotice);
  useEffect(onNoticeTaken, [onNoticeTaken]);
  const [form, setForm] = useState<'register' | 'deadlines' | null>(null);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<ThesesQuery>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(theses, query.page, showPage);
  const semesterId = query.semesterId ?? current?.id ?? '';

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyThesesQuery);
  }

  function finish(shownSemesterId: string) {
    setForm(null);
    change({ ...everyGroup, semesterId: shownSemesterId });
    options.reload();
    theses.reload();
  }

  const formProps = semesters.data && options.data && {
    semesters: semesters.data, options: options.data, initialSemesterId: semesterId || current?.id || '', action,
    onDone: finish, onCancel: () => setForm(null),
  };

  const showRegisterActions = Boolean(formProps && canRegister(active.role) && semesters.data!.length > 0);
  const showExportAction = Boolean(semesters.data && canExportTheses(active.role));

  return <>
    <ScreenMessages action={{ notice: action.notice || (action.error ? '' : arrivalNotice), error: action.error }} sources={[semesters, faculties, options, theses]} />
    {theses.data && <MilestoneStrip counts={theses.data.counts} query={query} onChoose={change} />}
    {semesters.data && options.data && <FilterBar label="Bộ lọc khóa luận" total={theses.data?.total} noun={noun} active={hasFilters(query)} onClear={clearFilters}>
      <SearchFilter label="Tìm khóa luận" placeholder="Sinh viên, đề tài hoặc giảng viên" value={searchText} onChange={setSearchText} />
      <SemesterFilter semesters={semesters.data} value={semesterId} allLabel="Tất cả học kỳ" onChange={id => change({ semesterId: id })} />
      {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
      {active.role !== 'DepartmentHead' && <DepartmentFilter departments={options.data.departments} facultyId={isAdmin ? query.facultyId : active.facultyId}
        value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
      <label>Kết quả
        <select value={query.status} onChange={event => change({ ...everyGroup, status: event.target.value as '' | ThesisStatus })}>
          <option value="">Tất cả kết quả</option>
          {Object.entries(thesisStatuses).map(([id, { label }]) => <option value={id} key={id}>{label}</option>)}
        </select>
      </label>
    </FilterBar>}
    {form === null && (showRegisterActions || showExportAction) && <div className="workspace-actions workspace-inline">
      {showExportAction && <ExportButton path={thesesExportPath(query, current?.id)} fallbackName="khoa-luan.xlsx" />}
      {showRegisterActions && active.role === 'Secretary' && <button className="workspace-button" type="button" onClick={() => setForm('deadlines')}><Icon name="calendar" size={18} />Đặt hạn các mốc</button>}
      {showRegisterActions && <button className="workspace-button workspace-primary" type="button" onClick={() => setForm('register')}><Icon name="certificate" size={18} />Đăng ký khóa luận</button>}
    </div>}
    {formProps && form === 'register' && <RegisterForm {...formProps} ownDepartmentId={active.role === 'DepartmentHead' ? active.departmentId : null} />}
    {formProps && form === 'deadlines' && <DeadlinesForm {...formProps} />}
    {theses.data && <section className="workspace-panel" aria-label="Danh sách khóa luận" aria-busy={theses.loading}>
      {theses.data.items.length > 0
        ? <>
          <ThesesTable theses={theses.data.items} showFaculty={isAdmin} showSemester={semesterId === ''} onOpen={onOpen} />
          <Pager data={theses.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <>
          <p className="workspace-empty">{describeEmptyList(active.role, semesters.data?.length === 0, hidesPartOfSemester(query))}</p>
          {query.semesterId !== '' && <OtherSemesters path={thesesPath({ ...query, semesterId: '', page: 1 })} noun={noun} onShow={() => change({ semesterId: '' })} />}
        </>}
    </section>}
    {!theses.data && theses.error === '' && <LoadingPanel />}
  </>;
}

function describeEmptyList(role: Role, withoutSemesters: boolean, filtered: boolean): string {
  if (withoutSemesters) return 'Chưa nhận được dữ liệu học kỳ từ Phòng Đào tạo.';
  if (filtered) return 'Không có khóa luận nào khớp bộ lọc.';
  if (canRegister(role)) return 'Học kỳ này chưa có khóa luận. Chọn Đăng ký khóa luận để thêm đề tài đầu tiên.';
  return role === 'Lecturer' ? 'Học kỳ này bạn chưa hướng dẫn, phản biện hoặc ngồi hội đồng khóa luận nào.' : 'Học kỳ này chưa có khóa luận.';
}

function ThesesTable({ theses, showFaculty, showSemester, onOpen }: {
  theses: ThesisSummary[]; showFaculty: boolean; showSemester: boolean; onOpen: (view: ThesisView) => void;
}) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách khóa luận">
    <table className="workspace-table workspace-stack-table theses-table">
      <thead><tr>
        <th scope="col">Sinh viên</th>
        <th scope="col">Đề tài</th>
        {showFaculty && <th scope="col">Khoa</th>}
        <th scope="col">Bộ môn</th>
        {showSemester && <th scope="col">Học kỳ</th>}
        <th scope="col">Hướng dẫn</th>
        <th scope="col">Mốc hiện tại</th>
        <th scope="col">Hạn</th>
        <th scope="col" className="workspace-num">Trùng lặp</th>
      </tr></thead>
      <tbody>{theses.map(thesis => <tr key={thesis.id}>
        <th scope="row">
          <RecordLink view={{ area: 'theses', id: thesis.id }} onOpen={onOpen}>{thesis.studentName}</RecordLink>
          <span className="student-code">{thesis.studentCode}</span>
        </th>
        <td data-label="Đề tài">{thesis.titleVi}</td>
        {showFaculty && <td data-label="Khoa">{thesis.facultyName}</td>}
        <td data-label="Bộ môn">{thesis.departmentName}</td>
        {showSemester && <td data-label="Học kỳ">{semesterName(thesis.semesterCode)}</td>}
        <td data-label="Hướng dẫn">{thesis.supervisor.name}</td>
        <td data-label="Mốc hiện tại"><span className="thesis-progress">
          <MilestoneTrack step={thesis.step} stopped={thesis.status === 'FAILED'} />
          <span className={thesis.status === 'FAILED' ? 'is-failed' : ''}>{describeProgress(thesis)}</span>
        </span></td>
        <td data-label="Hạn"><DueDate thesis={thesis} /></td>
        <td data-label="Trùng lặp" className="workspace-num"><PlagiarismRate rate={thesis.plagiarismRate} tooHigh={thesis.belowDefenceStandard} /></td>
      </tr>)}</tbody>
    </table>
  </div>;
}

function DueDate({ thesis: { dueOn, late, status } }: { thesis: ThesisSummary }) {
  if (dueOn === null || status !== 'IN_PROGRESS') return <span className="workspace-muted">—</span>;
  return <span className="due-date">{formatDay(dueOn)}{late && <StatusBadge tone="warning">Trễ hạn</StatusBadge>}</span>;
}
