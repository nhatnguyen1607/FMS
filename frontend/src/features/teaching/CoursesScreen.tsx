import { useCallback, useState } from 'react';
import type { FormEvent } from 'react';
import { changeFilters, hasActiveFilters, listPath } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { missingValue } from '../../shared/ProfileParts';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import type { Course, CourseOptions, CoursePage } from './teaching-api';

const emptyQuery = { search: '', facultyId: '', departmentId: '', page: 1 };
const coursesNoun = 'học phần';
const newCourse = 'new';

type CourseValues = { departmentId: string; majorId: string; code: string; name: string; credits: string };

export function CoursesScreen({ active }: { active: Assignment }) {
  const isAdmin = active.role === 'Admin';
  const canEdit = active.role === 'Secretary';
  const [query, setQuery] = useState(emptyQuery);
  const [openForm, setOpenForm] = useState<string | null>(null);
  const { page, ...filters } = query;
  const courses = useServerData<CoursePage>(listPath('/courses', filters, page));
  const options = useServerData<CourseOptions>('/courses/options');
  const faculties = useServerData<{ id: string; name: string }[]>(isAdmin ? '/faculties' : null);
  const action = useAction();
  const busy = action.busy || courses.loading;

  const applySearch = useCallback((search: string) => setQuery(current => changeFilters(current, { search })), []);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  const showPage = useCallback((next: number) => setQuery(current => ({ ...current, page: next })), []);
  useLastPage(courses, page, showPage);
  const change = (changes: Partial<typeof filters>) => setQuery(current => changeFilters(current, changes));
  const close = () => setOpenForm(null);

  function save(id: string | null, values: CourseValues) {
    const { departmentId, ...content } = values;
    void action.run({
      path: id === null ? '/courses' : `/courses/${id}`, method: id === null ? 'POST' : 'PUT',
      body: { ...content, departmentId: id === null ? departmentId : null, majorId: values.majorId || null, credits: Number(values.credits) },
      success: id === null ? `Đã thêm học phần ${values.code.trim()}.` : `Đã cập nhật học phần ${values.code.trim()}.`,
      onSuccess: () => { close(); courses.reload(); },
    });
  }

  function remove(course: Course) {
    if (!window.confirm(`Xóa học phần ${course.code} – ${course.name}?`)) return;
    void action.run({ path: `/courses/${course.id}`, method: 'DELETE', success: `Đã xóa học phần ${course.code}.`, onSuccess: courses.reload });
  }

  return <>
    <ScreenMessages action={action} sources={[courses, options, faculties]} />
    {options.data && <>
      <FilterBar label="Bộ lọc học phần" total={courses.data?.total} noun={coursesNoun} active={hasActiveFilters(query)}
        onClear={() => { setSearchText(''); setQuery(emptyQuery); }}>
        <SearchFilter label="Tìm học phần" placeholder="Mã hoặc tên học phần" value={searchText} onChange={setSearchText} />
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '' })} />}
        {active.role !== 'DepartmentHead' && <DepartmentFilter departments={options.data.departments} facultyId={isAdmin ? query.facultyId : active.facultyId}
          value={query.departmentId} onChange={departmentId => change({ departmentId })} />}
      </FilterBar>
      {canEdit && (openForm === newCourse
        ? <section className="workspace-panel teaching-new-section">
          <div className="workspace-panel-header"><h2>Thêm học phần</h2></div>
          <CourseForm options={options.data} submitLabel="Thêm học phần" busy={busy} onSubmit={values => save(null, values)} onCancel={close} />
        </section>
        : <div className="teaching-actions"><button className="workspace-button workspace-primary" type="button" onClick={() => setOpenForm(newCourse)}>Thêm học phần</button></div>)}
    </>}
    {courses.data && options.data ? <section className="workspace-panel" aria-label="Danh sách học phần" aria-busy={courses.loading}>
      {courses.data.items.length === 0
        ? <p className="workspace-empty">{hasActiveFilters(query) ? 'Không có học phần nào khớp bộ lọc.'
          : `Chưa có học phần nào. ${canEdit ? 'Chọn Thêm học phần để nhập mục đầu tiên.' : 'Giáo vụ Khoa nhập học phần của Khoa.'}`}</p>
        : <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng học phần">
            <table className="workspace-table workspace-stack-table courses-table">
              <thead><tr>
                <th scope="col">Mã học phần</th><th scope="col">Tên học phần</th><th scope="col" className="workspace-num">Số tín chỉ</th>
                <th scope="col">Bộ môn</th>{isAdmin && <th scope="col">Khoa</th>}<th scope="col">Chuyên ngành</th>{canEdit && <th scope="col">Thao tác</th>}
              </tr></thead>
              <tbody>{courses.data.items.map(course => openForm === course.id
                ? <tr className="section-open-row" key={course.id}><td colSpan={7}>
                  <CourseForm options={options.data!} course={course} submitLabel="Lưu thay đổi" busy={busy} onSubmit={values => save(course.id, values)} onCancel={close} />
                </td></tr>
                : <tr key={course.id}>
                  <th scope="row"><strong>{course.code}</strong></th>
                  <td data-label="Tên học phần">{course.name}</td>
                  <td data-label="Số tín chỉ" className="workspace-num">{course.credits}</td>
                  <td data-label="Bộ môn">{course.departmentName}</td>
                  {isAdmin && <td data-label="Khoa">{course.facultyName}</td>}
                  <td data-label="Chuyên ngành">{course.majorName ?? <span className="workspace-muted">{missingValue}</span>}</td>
                  {canEdit && <td><div className="workspace-inline section-actions">
                    <button className="workspace-button workspace-edit" type="button" disabled={busy} aria-label={`Sửa ${course.code}`} onClick={() => setOpenForm(course.id)}>Sửa</button>
                    <button className="workspace-button workspace-danger" type="button" disabled={busy} aria-label={`Xóa ${course.code}`} onClick={() => remove(course)}>Xóa</button>
                  </div></td>}
                </tr>)}</tbody>
            </table>
          </div>
          <Pager data={courses.data} page={page} noun={coursesNoun} onPageChange={showPage} />
        </>}
    </section> : (courses.loading || options.loading) && <LoadingPanel />}
  </>;
}

function CourseForm({ options, course, submitLabel, busy, onSubmit, onCancel }: {
  options: CourseOptions; course?: Course; submitLabel: string; busy: boolean; onSubmit: (values: CourseValues) => void; onCancel: () => void;
}) {
  const [values, setValues] = useState<CourseValues>({
    departmentId: course?.departmentId ?? '', majorId: course?.majorId ?? '', code: course?.code ?? '', name: course?.name ?? '',
    credits: course ? String(course.credits) : '',
  });
  const change = (changes: Partial<CourseValues>) => setValues(current => ({ ...current, ...changes }));

  function submit(event: FormEvent) {
    event.preventDefault();
    onSubmit(values);
  }

  return <form className="workspace-form section-form" aria-label={submitLabel} onSubmit={submit}>
    <div className="workspace-form-grid">
      <label>Mã học phần<input value={values.code} required maxLength={20} autoFocus autoComplete="off" onChange={event => change({ code: event.target.value })} /></label>
      <label>Tên học phần<input value={values.name} required minLength={2} maxLength={200} autoComplete="off" onChange={event => change({ name: event.target.value })} /></label>
      <label>Số tín chỉ<input type="number" value={values.credits} required min={1} max={99} onChange={event => change({ credits: event.target.value })} /></label>
      <label>Bộ môn<select value={values.departmentId} required disabled={course !== undefined} onChange={event => change({ departmentId: event.target.value })}>
        <option value="">Chọn Bộ môn</option>
        {options.departments.map(({ id, name }) => <option value={id} key={id}>{name}</option>)}
      </select></label>
      <label>Chuyên ngành (không bắt buộc)<select value={values.majorId} disabled={options.majors.length === 0} onChange={event => change({ majorId: event.target.value })}>
        <option value="">{options.majors.length === 0 ? 'Khoa chưa có chuyên ngành' : missingValue}</option>
        {options.majors.map(({ id, name }) => <option value={id} key={id}>{name}</option>)}
      </select></label>
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>{submitLabel}</button>
      <button className="workspace-button" type="button" disabled={busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
