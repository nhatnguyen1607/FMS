import { useCallback, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { changeFilters } from '../../shared/list-query';
import type { Page } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { OtherSemesters } from '../../shared/OtherSemesters';
import { reviewStatuses } from '../../shared/review-statuses';
import type { ReviewStatus } from '../../shared/review-statuses';
import { ReviewStatusBadge } from '../../shared/ReviewStatus';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { currentSemester, formatTime, semesterName, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { useLastPage } from '../../shared/use-list-controls';
import { CouncilForm } from './CouncilForm';
import type { CouncilSummary, ThesisOptions } from './theses-api';
import { councilsPath, emptyCouncilsQuery, hasFilters, hidesPartOfSemester } from './theses-query';
import type { CouncilsQuery } from './theses-query';
import type { ThesisView } from './thesis-address';
import { RecordLink } from './ThesisParts';

const noun = 'hội đồng';

export function CouncilsScreen({ active, query, onQueryChange, onOpen }: {
  active: Assignment;
  query: CouncilsQuery;
  onQueryChange: Dispatch<SetStateAction<CouncilsQuery>>;
  onOpen: (view: ThesisView) => void;
}) {
  const isAdmin = active.role === 'Admin';
  const semesters = useServerData<Semester[]>('/semesters');
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);
  const options = useServerData<ThesisOptions>('/theses/options');
  const current = currentSemester(semesters.data ?? [], todayText());
  const councils = useServerData<Page<CouncilSummary>>(semesters.data ? councilsPath(query, current?.id) : null);
  const action = useAction();
  const [creating, setCreating] = useState(false);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  useLastPage(councils, query.page, showPage);
  const change = (changes: Partial<CouncilsQuery>) => onQueryChange(old => changeFilters(old, changes));
  const semesterId = query.semesterId ?? current?.id ?? '';
  const isHead = active.role === 'DepartmentHead';

  function create(content: object, chosenSemesterId: string) {
    void action.run({
      path: '/thesis-councils', method: 'POST', body: { ...content, semesterId: chosenSemesterId },
      success: 'Đã lưu hội đồng dưới dạng bản nháp. Mở hội đồng để gửi Trưởng khoa.',
      onSuccess: () => { setCreating(false); onQueryChange({ ...emptyCouncilsQuery, semesterId: chosenSemesterId }); councils.reload(); },
    });
  }

  return <>
    <ScreenMessages action={action} sources={[semesters, faculties, options, councils]} />
    {semesters.data && options.data && <>
      <FilterBar label="Bộ lọc hội đồng" total={councils.data?.total} noun={noun} active={hasFilters(query)} onClear={() => onQueryChange(emptyCouncilsQuery)}>
        <SemesterFilter semesters={semesters.data} value={semesterId} allLabel="Tất cả học kỳ" onChange={id => change({ semesterId: id })} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
        {!isHead && <DepartmentFilter departments={options.data.departments} facultyId={isAdmin ? query.facultyId : active.facultyId}
          value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
        <label>Trạng thái
          <select value={query.status} onChange={event => change({ status: event.target.value as '' | ReviewStatus, overdue: '' })}>
            <option value="">Tất cả trạng thái</option>
            {Object.entries(reviewStatuses).map(([id, { label }]) => <option value={id} key={id}>{label}</option>)}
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
      {isHead && semesters.data.length > 0 && (creating
        ? <CouncilForm heading="Lập hội đồng" semesters={semesters.data} initialSemesterId={semesterId || current?.id || ''} busy={action.busy}
          onSubmit={create} onCancel={() => setCreating(false)} />
        : <div className="workspace-actions">
          <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}><Icon name="council" size={18} />Lập hội đồng</button>
        </div>)}
    </>}
    {councils.data && <section className="workspace-panel" aria-label="Danh sách hội đồng" aria-busy={councils.loading}>
      {councils.data.items.length > 0
        ? <>
          <CouncilsTable councils={councils.data.items} showFaculty={isAdmin} showSemester={semesterId === ''} onOpen={onOpen} />
          <Pager data={councils.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <>
          <p className="workspace-empty">{hidesPartOfSemester(query) ? 'Không có hội đồng nào khớp bộ lọc.'
            : isHead ? 'Học kỳ này chưa có hội đồng. Chọn Lập hội đồng khi đã có khóa luận đạt kiểm tra đạo văn.'
            : 'Học kỳ này chưa có hội đồng. Trưởng Bộ môn lập hội đồng khi có khóa luận đạt kiểm tra đạo văn.'}</p>
          {query.semesterId !== '' && <OtherSemesters path={councilsPath({ ...query, semesterId: '', page: 1 })} noun={noun} onShow={() => change({ semesterId: '' })} />}
        </>}
    </section>}
    {!councils.data && councils.error === '' && <LoadingPanel />}
  </>;
}

function CouncilsTable({ councils, showFaculty, showSemester, onOpen }: {
  councils: CouncilSummary[]; showFaculty: boolean; showSemester: boolean; onOpen: (view: ThesisView) => void;
}) {
  const missing = <span className="workspace-muted">Chưa đặt</span>;
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách hội đồng">
    <table className="workspace-table workspace-stack-table">
      <thead><tr>
        <th scope="col">Hội đồng</th>
        {showFaculty && <th scope="col">Khoa</th>}
        <th scope="col">Bộ môn</th>
        {showSemester && <th scope="col">Học kỳ</th>}
        <th scope="col">Thời gian</th>
        <th scope="col">Phòng</th>
        <th scope="col" className="workspace-num">Thành viên</th>
        <th scope="col" className="workspace-num">Khóa luận</th>
        <th scope="col">Trạng thái</th>
      </tr></thead>
      <tbody>{councils.map(council => <tr key={council.id}>
        <th scope="row"><span className="record-name"><span className="entity-icon"><Icon name="council" size={19} /></span>
          <RecordLink view={{ area: 'councils', id: council.id }} onOpen={onOpen}>{council.name}</RecordLink></span></th>
        {showFaculty && <td data-label="Khoa">{council.facultyName}</td>}
        <td data-label="Bộ môn">{council.departmentName}</td>
        {showSemester && <td data-label="Học kỳ">{semesterName(council.semesterCode)}</td>}
        <td data-label="Thời gian">{council.defendsAt ? formatTime(council.defendsAt) : missing}</td>
        <td data-label="Phòng">{council.room ?? missing}</td>
        <td data-label="Thành viên" className="workspace-num">{formatNumber(council.members)}</td>
        <td data-label="Khóa luận" className="workspace-num">{formatNumber(council.theses)}</td>
        <td data-label="Trạng thái"><ReviewStatusBadge status={council.status} /></td>
      </tr>)}</tbody>
    </table>
  </div>;
}
