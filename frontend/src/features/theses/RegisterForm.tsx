import { useCallback, useState } from 'react';
import type { FormEvent } from 'react';
import { SearchFilter } from '../../shared/ListFilters';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { formatDay, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useSearchText } from '../../shared/use-list-controls';
import { DateFields } from './DeadlinesForm';
import type { TermFormProps } from './DeadlinesForm';
import { milestoneNames } from './theses-api';
import type { LecturerChoices, StudentChoice } from './theses-api';
import { checkDates, emptyDates } from './thesis-forms';
import { LecturerSelect } from './ThesisParts';
import { TitleFields } from './TitleFields';

export function RegisterForm({ semesters, options, initialSemesterId, ownDepartmentId, action, onDone, onCancel }: TermFormProps & {
  ownDepartmentId: string | null;
}) {
  const [semesterId, setSemesterId] = useState(initialSemesterId);
  const [student, setStudent] = useState<StudentChoice | null>(null);
  const [departmentId, setDepartmentId] = useState(ownDepartmentId ?? '');
  const [supervisorId, setSupervisorId] = useState('');
  const [titles, setTitles] = useState({ titleVi: '', titleEn: '' });
  const [dates, setDates] = useState<readonly string[]>(emptyDates);
  const [error, setError] = useState('');
  const lecturers = useServerData<LecturerChoices>(`/theses/lecturers?semesterId=${semesterId}`);
  const knownDates = options.deadlines.find(deadline => deadline.semesterId === semesterId)?.dates;

  function chooseSemester(id: string) {
    setSemesterId(id);
    setStudent(null);
    setSupervisorId('');
  }

  function findProblem(): string {
    if (!student) return 'Hãy chọn sinh viên.';
    if (!departmentId) return 'Hãy chọn Bộ môn.';
    if (!supervisorId) return 'Hãy chọn giảng viên hướng dẫn.';
    if (!titles.titleVi.trim() || !titles.titleEn.trim()) return 'Hãy nhập tên đề tài bằng tiếng Việt và tiếng Anh.';
    return knownDates ? '' : checkDates(dates);
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const problem = findProblem();
    setError(problem);
    if (problem || !student) return;
    void action.run({
      path: '/theses', method: 'POST',
      body: { studentId: student.id, semesterId, departmentId, supervisorId, ...titles, deadlines: knownDates ? undefined : dates },
      success: `Đã đăng ký khóa luận cho ${student.name}.`,
      onSuccess: () => onDone(semesterId),
    });
  }

  return <form className="workspace-panel workspace-form thesis-form" noValidate onSubmit={submit}>
    <h2>Đăng ký khóa luận</h2>
    <SourceErrors sources={[lecturers]} />
    <div className="workspace-form-grid">
      <SemesterFilter semesters={semesters} value={semesterId} onChange={chooseSemester} />
      {ownDepartmentId === null && <label>Bộ môn
        <select value={departmentId} onChange={event => setDepartmentId(event.target.value)}>
          <option value="">Chọn Bộ môn</option>
          {options.departments.map(({ id, name }) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>}
      {lecturers.data && <LecturerSelect label="Giảng viên hướng dẫn" choices={lecturers.data} value={supervisorId} countsLoad onChange={setSupervisorId} />}
    </div>
    {lecturers.data?.limit === null && <p className="workspace-hint">Số khóa luận tối đa mỗi giảng viên hướng dẫn chưa cấu hình, nên hệ thống chưa giới hạn.</p>}
    {student
      ? <div className="chosen-student">
        <p><strong>{student.name}</strong> <span className="workspace-muted">{student.code}</span>
          {student.failedSemesterCode && <span className="workspace-hint"> Làm lại sau khi không đạt ở {semesterName(student.failedSemesterCode)}.</span>}</p>
        <button className="workspace-button" type="button" onClick={() => setStudent(null)}>Chọn sinh viên khác</button>
      </div>
      : <StudentPicker key={semesterId} semesterId={semesterId} onPick={setStudent} />}
    <TitleFields titles={titles} onChange={setTitles} />
    {knownDates
      ? <p className="workspace-hint">Hạn các mốc theo học kỳ đã chọn: {knownDates.map((date, index) => `${milestoneNames[index]} ${formatDay(date)}`).join(', ')}.</p>
      : <DateFields dates={dates} onChange={setDates} />}
    {error && <p className="workspace-field-error" role="alert">{error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Đăng ký</button>
      <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}

function StudentPicker({ semesterId, onPick }: { semesterId: string; onPick: (student: StudentChoice) => void }) {
  const [search, setSearch] = useState('');
  const [text, setText] = useSearchText(search, useCallback((next: string) => setSearch(next), []));
  const students = useServerData<StudentChoice[]>(`/theses/students?${new URLSearchParams({ semesterId, search })}`);

  return <div className="student-picker">
    <SearchFilter label="Sinh viên" placeholder="Tên hoặc mã sinh viên" value={text} onChange={setText} />
    <SourceErrors sources={[students]} />
    {!students.data && students.loading && <LoadingPanel />}
    {students.data?.length === 0 && <p className="workspace-hint">Không có sinh viên phù hợp. Sinh viên đang làm hoặc đã đạt khóa luận không có trong danh sách này.</p>}
    {students.data && students.data.length > 0 && <ul>
      {students.data.map(student => <li key={student.id}>
        <button type="button" onClick={() => onPick(student)}>
          <strong>{student.name}</strong><span>{student.code}</span>
          {student.failedSemesterCode && <span>Không đạt {semesterName(student.failedSemesterCode)}</span>}
        </button>
      </li>)}
    </ul>}
  </div>;
}
