import { DateInput } from '../../shared/DateInput';
import { FieldProblem, GroupProblem, isWrong } from '../../shared/form-problems';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { formatDay } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import type { ServerData } from '../../shared/server-data';
import { describePeriods, periods, weekdayName } from '../../shared/timetable';
import { timetableNotice } from './eoffice-api';
import type { ClassOptions } from './eoffice-api';
import { datesForSession, sessionKeyOf } from './request-form';
import type { RequestDraft, RequestProblems } from './request-form';

export function ClassChangeFields({ draft, semesters, semesterId, options, disabled, problems, onChange }: {
  draft: RequestDraft;
  semesters: readonly Semester[];
  semesterId: string;
  options: ServerData<ClassOptions>;
  disabled: boolean;
  problems: RequestProblems;
  onChange: (changes: Partial<RequestDraft>) => void;
}) {
  const classes = options.data?.classes ?? [];
  const selectedClass = classes.find(item => item.classCode === draft.classCode) ?? null;
  const sessions = selectedClass?.sessions ?? [];
  const selectedSession = sessions.find(item => sessionKeyOf(item) === draft.sessionKey) ?? null;
  const matchingDates = options.data && selectedSession
    ? datesForSession(options.data.startsOn, options.data.endsOn, selectedSession.weekday)
    : [];

  function chooseSemester(nextId: string) {
    onChange({
      semesterId: nextId,
      classCode: '',
      sessionKey: '',
      oldDate: '',
      newDate: '',
      newFirstPeriod: '',
      newLastPeriod: '',
      newRoom: '',
    });
  }

  function chooseClass(classCode: string) {
    onChange({ classCode, sessionKey: '', oldDate: '' });
  }

  function chooseSession(sessionKey: string) {
    const session = sessions.find(item => sessionKeyOf(item) === sessionKey) ?? null;
    onChange({
      sessionKey,
      oldDate: '',
      newFirstPeriod: draft.newFirstPeriod || (session ? String(session.firstPeriod) : ''),
      newLastPeriod: draft.newLastPeriod || (session ? String(session.lastPeriod) : ''),
      newRoom: draft.newRoom || (session ? session.room : ''),
    });
  }

  return <div className="class-change-fields">
    <SourceErrors sources={[options]} />
    <div className="workspace-form-grid">
      <SemesterFilter semesters={semesters} value={semesterId} onChange={chooseSemester} />
      {options.data && classes.length > 0 && <>
        <label>Lớp học phần
          <select value={draft.classCode} aria-invalid={isWrong(problems.classCode)} disabled={disabled} onChange={event => chooseClass(event.target.value)}>
            <option value="">Chọn lớp học phần</option>
            {classes.map(item => <option value={item.classCode} key={item.classCode}>{item.classCode} · {item.courseName}</option>)}
          </select>
          <FieldProblem text={problems.classCode} />
        </label>
        <label>Buổi học cần đổi
          <select value={draft.sessionKey} aria-invalid={isWrong(problems.sessionKey)} disabled={disabled || !selectedClass} onChange={event => chooseSession(event.target.value)}>
            <option value="">{selectedClass ? 'Chọn buổi học' : 'Chọn lớp trước'}</option>
            {sessions.map(session => {
              const key = sessionKeyOf(session);
              return <option value={key} key={key}>{weekdayName(session.weekday)}, {describePeriods(session)}, phòng {session.room}</option>;
            })}
          </select>
          <FieldProblem text={problems.sessionKey} />
        </label>
        <label>Ngày học cũ
          <select value={draft.oldDate} aria-invalid={isWrong(problems.oldDate)} disabled={disabled || !selectedSession} onChange={event => onChange({ oldDate: event.target.value })}>
            <option value="">{selectedSession ? 'Chọn ngày học cũ' : 'Chọn buổi học trước'}</option>
            {selectedSession && matchingDates.map(date => (
              <option value={date} key={date}>{weekdayName(selectedSession.weekday)}, {formatDay(date)}</option>
            ))}
          </select>
          <FieldProblem text={problems.oldDate} />
        </label>
      </>}
    </div>
    {!options.data && options.loading && <LoadingPanel />}
    {options.data && classes.length === 0 && (
      <p className="workspace-hint">Chưa có lớp nào trong bản phân công đã duyệt ở học kỳ này.</p>
    )}
    {classes.length === 0 && <GroupProblem text={problems.classCode} />}
    {options.data && classes.length > 0 && <div className="workspace-form-grid">
      <label>Ngày học mới
        <DateInput
          min={options.data.startsOn}
          max={options.data.endsOn}
          value={draft.newDate}
          disabled={disabled}
          problem={problems.newDate}
          onChange={day => onChange({ newDate: day })} />
      </label>
      <label>Tiết bắt đầu mới
        <select value={draft.newFirstPeriod} aria-invalid={isWrong(problems.newFirstPeriod)} disabled={disabled} onChange={event => onChange({ newFirstPeriod: event.target.value })}>
          <option value="">Chọn tiết</option>
          {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
        </select>
        <FieldProblem text={problems.newFirstPeriod} />
      </label>
      <label>Tiết kết thúc mới
        <select value={draft.newLastPeriod} aria-invalid={isWrong(problems.newLastPeriod)} disabled={disabled} onChange={event => onChange({ newLastPeriod: event.target.value })}>
          <option value="">Chọn tiết</option>
          {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
        </select>
        <FieldProblem text={problems.newLastPeriod} />
      </label>
      <label>Phòng học mới
        <input
          type="text"
          maxLength={50}
          value={draft.newRoom}
          disabled={disabled}
          aria-invalid={isWrong(problems.newRoom)}
          onChange={event => onChange({ newRoom: event.target.value })} />
        <FieldProblem text={problems.newRoom} />
      </label>
    </div>}
    <p className="workspace-hint">{timetableNotice}</p>
  </div>;
}
