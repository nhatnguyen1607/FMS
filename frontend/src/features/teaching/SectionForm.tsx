import { useCallback, useState } from 'react';
import type { FormEvent } from 'react';
import { listPath } from '../../shared/list-query';
import { SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { useSearchText } from '../../shared/use-list-controls';
import { checkSection, emptySession } from './section-form';
import type { SectionValues, SessionValues } from './section-form';
import { classTypeLabels, languageLabels } from './teaching-api';
import type { ClassType, CoursePage, Language, SectionCourse } from './teaching-api';
import { weekdayName, weekdays } from './timetable';

const mostCourses = 100;

export function SectionForm({ departmentId, initialValues, initialCourse, submitLabel, busy, onSubmit, onCancel }: {
  departmentId: string;
  initialValues: SectionValues;
  initialCourse?: SectionCourse;
  submitLabel: string;
  busy: boolean;
  onSubmit: (values: SectionValues) => void;
  onCancel: () => void;
}) {
  const [values, setValues] = useState(initialValues);
  const [error, setError] = useState('');
  const change = (changes: Partial<SectionValues>) => setValues(current => ({ ...current, ...changes }));

  function changeSession(index: number, changes: Partial<SessionValues>) {
    change({ sessions: values.sessions.map((session, position) => position === index ? { ...session, ...changes } : session) });
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const problem = checkSection(values);
    setError(problem ?? '');
    if (!problem) onSubmit(values);
  }

  return <form className="workspace-form section-form" aria-label={submitLabel} noValidate onSubmit={submit}>
    <CourseField departmentId={departmentId} value={values.courseId} initialCourse={initialCourse} onChange={courseId => change({ courseId })} />
    <div className="workspace-form-grid">
      <label>Mã lớp<input value={values.classCode} maxLength={30} autoComplete="off" onChange={event => change({ classCode: event.target.value })} /></label>
      <label>Sĩ số<input value={values.studentCount} inputMode="numeric" maxLength={4} autoComplete="off" onChange={event => change({ studentCount: event.target.value })} /></label>
      <Choice label="Loại lớp" options={classTypeLabels} value={values.classType} onChange={classType => change({ classType: classType as ClassType })} />
      <Choice label="Ngôn ngữ giảng dạy" options={languageLabels} value={values.language} onChange={language => change({ language: language as Language })} />
    </div>
    <fieldset className="session-fields">
      <legend>Lịch học hằng tuần</legend>
      {values.sessions.map((session, index) => <div className="session-row" key={index} role="group" aria-label={`Buổi ${index + 1}`}>
        <label>Ngày<select value={session.weekday} onChange={event => changeSession(index, { weekday: event.target.value })}>
          {weekdays.map(weekday => <option value={weekday} key={weekday}>{weekdayName(weekday)}</option>)}
        </select></label>
        <label>Từ tiết<input value={session.firstPeriod} inputMode="numeric" maxLength={2} onChange={event => changeSession(index, { firstPeriod: event.target.value })} /></label>
        <label>Đến tiết<input value={session.lastPeriod} inputMode="numeric" maxLength={2} onChange={event => changeSession(index, { lastPeriod: event.target.value })} /></label>
        <label>Phòng<input value={session.room} maxLength={50} onChange={event => changeSession(index, { room: event.target.value })} /></label>
        {values.sessions.length > 1 && <button className="workspace-button workspace-danger" type="button" aria-label={`Bỏ buổi ${index + 1}`}
          onClick={() => change({ sessions: values.sessions.filter((_, position) => position !== index) })}>Bỏ</button>}
      </div>)}
      <button className="workspace-button workspace-edit" type="button" onClick={() => change({ sessions: [...values.sessions, emptySession] })}>Thêm buổi học</button>
    </fieldset>
    {error && <p className="workspace-field-error" role="alert">{error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>{submitLabel}</button>
      <button className="workspace-button" type="button" disabled={busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}

function Choice({ label, options, value, onChange }: { label: string; options: Record<string, string>; value: string; onChange: (value: string) => void }) {
  return <label>{label}
    <select value={value} onChange={event => onChange(event.target.value)}>
      {Object.entries(options).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
    </select>
  </label>;
}

/** The search narrows the list on the server, so a department may have more courses than one list shows. */
function CourseField({ departmentId, value, initialCourse, onChange }: {
  departmentId: string; value: string; initialCourse: SectionCourse | undefined; onChange: (courseId: string) => void;
}) {
  const [search, setSearch] = useState('');
  const applySearch = useCallback((text: string) => setSearch(text), []);
  const [text, setText] = useSearchText(search, applySearch);
  const courses = useServerData<CoursePage>(listPath('/courses', { departmentId, search }, 1, mostCourses));
  const found: Pick<SectionCourse, 'id' | 'code' | 'name' | 'credits'>[] = courses.data?.items ?? [];
  const choices = initialCourse && !found.some(({ id }) => id === initialCourse.id) ? [initialCourse, ...found] : found;

  return <>
    <SourceErrors sources={[courses]} />
    <div className="workspace-form-grid">
      <label>Tìm học phần<input type="search" value={text} placeholder="Mã hoặc tên học phần" onChange={event => setText(event.target.value)} /></label>
      <label>Học phần
        <select value={choices.some(({ id }) => id === value) ? value : ''} onChange={event => onChange(event.target.value)}>
          <option value="">{choices.length === 0 && !courses.loading ? 'Bộ môn chưa có học phần phù hợp' : 'Chọn học phần'}</option>
          {choices.map(({ id, code, name, credits }) => <option value={id} key={id}>{code} – {name} ({credits} tín chỉ)</option>)}
        </select>
      </label>
    </div>
  </>;
}
