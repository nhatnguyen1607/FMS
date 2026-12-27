import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { nameWithCode } from '../../shared/names';
import { SourceErrors } from '../../shared/ScreenMessages';
import { academicYearName, academicYears, currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StudentPicker } from '../../shared/StudentPicker';
import type { StudentItem } from '../../shared/StudentPicker';
import { confirmLeaving, useUnsavedChanges } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { CreateResult, StudentProjectDetail } from './student-research-api';
import {
  addProjectMember,
  checkProject,
  chooseProjectLeader,
  emptyProjectDraft,
  isProjectDirty,
  projectCreateBody,
  projectDraftOf,
  projectEditBody,
  removeProjectMember,
} from './student-research-forms';
import type { ProjectDraft } from './student-research-forms';

export function ProjectForm({ mode, edited, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  edited?: StudentProjectDetail;
  action: ReturnType<typeof useAction>;
  onDone: (id: string) => void;
  onCancel: () => void;
}) {
  const today = todayText();
  const semesters = useServerData<Semester[]>('/semesters');
  const [initialDraft] = useState<ProjectDraft>(() => (
    edited ? projectDraftOf(edited) : emptyProjectDraft()
  ));
  const [draft, setDraft] = useState<ProjectDraft>(initialDraft);
  const [refusedMember, setRefusedMember] = useState('');
  const [sent, setSent] = useState(false);

  const semesterYears = academicYears(semesters.data ?? []);
  const years = edited && !semesterYears.includes(edited.academicYear)
    ? [edited.academicYear, ...semesterYears].sort((a, b) => b - a)
    : semesterYears;
  const defaultYear = String(
    edited?.academicYear ?? currentSemester(semesters.data ?? [], today)?.academicYear ?? years[0] ?? '',
  );
  const effectiveYear = draft.academicYear || defaultYear;
  const normalized: ProjectDraft = { ...draft, academicYear: effectiveYear };
  const { form, problems, check } = useFormProblems(checkProject(normalized, today));
  const releaseChanges = useUnsavedChanges(isProjectDirty(initialDraft, draft, defaultYear));
  const pickedIds = new Set(draft.members.map(member => member.id));
  const withoutYears = mode === 'create' && semesters.data !== null && years.length === 0;

  function change(changes: Partial<ProjectDraft>) {
    setDraft(old => ({ ...old, ...changes }));
    setRefusedMember('');
  }

  function pickStudent(student: StudentItem | null) {
    if (!student) return;
    if (draft.members.length >= 20 && !pickedIds.has(student.id)) {
      setRefusedMember('Nhóm tối đa 20 sinh viên.');
      return;
    }
    const result = addProjectMember(draft.members, student);
    if (result.duplicate) {
      setRefusedMember('Mỗi sinh viên chỉ có một lần trong nhóm.');
      return;
    }
    change({ members: result.members });
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;

    setSent(true);
    if (edited) {
      void action.run({
        path: `/student-projects/${edited.id}`,
        method: 'PUT',
        body: projectEditBody(normalized, edited.version),
        success: 'Đã cập nhật đề tài và gửi duyệt lại.',
        onSuccess: () => {
          releaseChanges();
          onDone(edited.id);
        },
      });
      return;
    }
    void action.run<CreateResult>({
      path: '/student-projects',
      method: 'POST',
      body: projectCreateBody(normalized),
      success: 'Đã đăng ký đề tài sinh viên nghiên cứu.',
      onSuccess: result => {
        releaseChanges();
        onDone(result.id);
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-panel workspace-form sr-form" ref={form} noValidate onSubmit={submit}>
    <h2>{mode === 'edit' ? 'Sửa đề tài' : 'Đăng ký đề tài'}</h2>
    <SourceErrors sources={[semesters]} />
    {withoutYears && (
      <p className="workspace-notice tone-warning">Chưa nhận được năm học từ Phòng Đào tạo nên chưa đăng ký được đề tài.</p>
    )}

    <div className="workspace-form-grid">
      <label>Năm học
        <select
          value={effectiveYear}
          aria-invalid={isWrong(problems.academicYear)}
          disabled={action.busy || years.length === 0}
          onChange={event => change({ academicYear: event.target.value })}>
          {years.length === 0 && <option value="">Chưa có năm học</option>}
          {years.map(year => <option value={String(year)} key={year}>{academicYearName(year)}</option>)}
        </select>
        <FieldProblem text={problems.academicYear} />
      </label>
      <label>Hạn nghiệm thu
        <DateInput
          min={today}
          value={draft.dueOn}
          disabled={action.busy}
          problem={problems.dueOn}
          onChange={day => change({ dueOn: day })} />
      </label>
    </div>

    <label>Tên đề tài
      <input
        type="text"
        maxLength={300}
        value={draft.title}
        disabled={action.busy}
        placeholder="Nhập tên đề tài sinh viên nghiên cứu"
        aria-invalid={isWrong(problems.title)}
        onChange={event => change({ title: event.target.value })} />
      <FieldProblem text={problems.title} />
    </label>

    <div className="sr-members-group">
      <div className="sr-members-head">
        <span className="workspace-field-label">Nhóm sinh viên ({draft.members.length}/20)</span>
        <span className="workspace-hint">Chọn sinh viên bên dưới để thêm vào nhóm và đánh dấu đúng một trưởng nhóm.</span>
      </div>
      {draft.members.length > 0 ? (
        <ul className="sr-members" aria-label="Danh sách sinh viên đã chọn">
          {draft.members.map(member => (
            <li key={member.id}>
              <span className="sr-member-name">
                <strong>{nameWithCode(member.name, member.code)}</strong>
              </span>
              <div className="sr-member-controls">
                <label className="workspace-check">
                  <input
                    type="radio"
                    name="project-leader"
                    checked={member.isLeader}
                    disabled={action.busy}
                    onChange={() => change({ members: chooseProjectLeader(draft.members, member.id) })} />
                  <span>Trưởng nhóm</span>
                </label>
                <button
                  className="workspace-button workspace-danger"
                  type="button"
                  disabled={action.busy}
                  aria-label={`Xóa ${nameWithCode(member.name, member.code)} khỏi nhóm`}
                  onClick={() => change({ members: removeProjectMember(draft.members, member.id) })}>
                  Xóa
                </button>
              </div>
            </li>
          ))}
        </ul>
      ) : (
        <p className="workspace-hint">Chưa có sinh viên nào trong nhóm.</p>
      )}

      <StudentPicker<StudentItem>
        student={null}
        path={search => `/student-projects${edited ? `/${edited.id}` : ''}/students?${new URLSearchParams({ search })}`}
        emptyText={`Không có sinh viên phù hợp đang học trong ${edited?.faculty.name ?? 'Khoa'}.`}
        disabled={action.busy}
        renderOptionExtra={student => pickedIds.has(student.id) ? <span className="workspace-muted">Đã thêm</span> : null}
        onPick={pickStudent} />
      <GroupProblem text={refusedMember || problems.members} />
    </div>

    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy || withoutYears}>
        {mode === 'edit' ? 'Lưu thay đổi' : 'Đăng ký đề tài'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
