import { useState } from 'react';
import type { FormEvent } from 'react';
import { advisingEntryKindLabels } from './advising-words';
import type { AdvisingEntryKind } from './advising-words';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { nameWithCode } from '../../shared/names';
import { todayText } from '../../shared/semesters';
import { StudentPicker } from '../../shared/StudentPicker';
import { confirmLeaving, useUnsavedChanges } from '../../shared/unsaved-changes';
import { UploadProgress } from '../../shared/UploadProgress';
import type { useAction } from '../../shared/use-action';
import { formatFileSize } from './advising-api';
import type { AdvisingEntryDetail, ClassRef, EntryCreateResult, StudentRef } from './advising-api';
import { checkEntry, emptyEntryDraft, entryDraftOf, entryFormBody, isEntryDirty } from './advising-form';
import type { EntryDraft } from './advising-form';

export function EntryForm({
  mode,
  edited,
  classOptions = [],
  fixedClass,
  fixedKind,
  fixedStudent,
  action,
  onDone,
  onCancel,
}: {
  mode: 'create' | 'edit';
  edited?: AdvisingEntryDetail;
  classOptions?: readonly ClassRef[];
  fixedClass?: ClassRef;
  fixedKind?: AdvisingEntryKind;
  fixedStudent?: StudentRef;
  action: ReturnType<typeof useAction>;
  onDone: (id: string) => void;
  onCancel: () => void;
}) {
  const today = todayText();
  const defaultClassId = fixedClass?.id ?? (classOptions.length === 1 ? classOptions[0].id : '');
  const [initialDraft] = useState<EntryDraft>(() => (
    edited
      ? entryDraftOf(edited)
      : emptyEntryDraft(today, { classId: defaultClassId, kind: fixedKind, student: fixedStudent })
  ));
  const [draft, setDraft] = useState<EntryDraft>(initialDraft);
  const [file, setFile] = useState<File | null>(null);
  const [removeFile, setRemoveFile] = useState(false);
  const { form, problems, check } = useFormProblems(checkEntry(draft, today, file));
  const [sent, setSent] = useState(false);
  const releaseChanges = useUnsavedChanges(isEntryDirty(initialDraft, draft, file, removeFile));

  const heading = mode === 'edit' ? 'Sửa ghi nhận sổ tay' : 'Ghi sổ tay cố vấn';
  const shownClass = edited?.class ?? fixedClass ?? classOptions.find(item => item.id === draft.classId) ?? null;

  function change(changes: Partial<EntryDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function changeClass(classId: string) {
    setDraft(old => ({ ...old, classId, student: null }));
  }

  function changeKind(kind: AdvisingEntryKind) {
    setDraft(old => ({
      ...old,
      kind,
      student: kind === 'COUNSELLING' ? old.student : null,
    }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;

    const body = entryFormBody(draft, {
      mode,
      file,
      removeFile: mode === 'edit' && removeFile,
      version: edited?.version,
    });
    setSent(true);
    if (edited) {
      void action.run({
        path: `/advising/entries/${edited.id}`,
        method: 'PUT',
        body,
        success: 'Đã cập nhật ghi nhận sổ tay.',
        onSuccess: () => {
          releaseChanges();
          onDone(edited.id);
        },
      });
      return;
    }
    void action.run<EntryCreateResult>({
      path: '/advising/entries',
      method: 'POST',
      body,
      success: 'Đã lưu ghi nhận sổ tay.',
      onSuccess: result => {
        releaseChanges();
        onDone(result.id);
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  const fileLabel = edited?.file && !removeFile
    ? `Biên bản PDF mới, bỏ trống để giữ ${edited.file.name} (${formatFileSize(edited.file.size)})`
    : 'Biên bản PDF (tối đa 20 MB, không bắt buộc)';

  return <form className="workspace-panel workspace-form advising-form" ref={form} noValidate onSubmit={submit}>
    <h2>{heading}</h2>

    <div className="workspace-form-grid">
      {mode === 'edit' || fixedClass ? (
        <div className="workspace-field">
          <span className="workspace-field-label">Lớp sinh viên</span>
          <p className="advising-fixed-value">{shownClass ? `Lớp ${shownClass.code}` : '—'}</p>
        </div>
      ) : (
        <label>Lớp sinh viên
          <select value={draft.classId} aria-invalid={isWrong(problems.classId)} disabled={action.busy} onChange={event => changeClass(event.target.value)}>
            <option value="">Chọn lớp sinh viên</option>
            {classOptions.map(item => (
              <option value={item.id} key={item.id}>Lớp {item.code}</option>
            ))}
          </select>
          <FieldProblem text={problems.classId} />
        </label>
      )}

      {mode === 'edit' || fixedKind ? (
        <div className="workspace-field">
          <span className="workspace-field-label">Loại ghi nhận</span>
          <p className="advising-fixed-value">{advisingEntryKindLabels[draft.kind]}</p>
        </div>
      ) : (
        <label>Loại ghi nhận
          <select value={draft.kind} disabled={action.busy} onChange={event => changeKind(event.target.value as AdvisingEntryKind)}>
            <option value="CLASS_MEETING">{advisingEntryKindLabels.CLASS_MEETING}</option>
            <option value="COUNSELLING">{advisingEntryKindLabels.COUNSELLING}</option>
          </select>
        </label>
      )}

      <label>Ngày thực hiện
        <DateInput
          max={today}
          value={draft.heldOn}
          disabled={action.busy}
          problem={problems.heldOn}
          onChange={day => change({ heldOn: day })} />
      </label>
    </div>

    {draft.kind === 'COUNSELLING' && (
      fixedStudent ? (
        <div className="workspace-field">
          <span className="workspace-field-label">Sinh viên</span>
          <p className="advising-fixed-value">{nameWithCode(fixedStudent.name, fixedStudent.code)}</p>
        </div>
      ) : draft.classId ? (
        <StudentPicker<StudentRef>
          key={draft.classId}
          student={draft.student}
          path={search => `/advising/classes/${draft.classId}/students?${new URLSearchParams({ search })}`}
          emptyText="Không có sinh viên phù hợp trong lớp này."
          disabled={action.busy}
          problem={problems.student}
          onPick={student => change({ student })} />
      ) : (
        <p className="workspace-hint">Hãy chọn lớp sinh viên trước khi chọn sinh viên cần tư vấn.</p>
      )
    )}

    <label>Nội dung
      <textarea
        rows={5}
        maxLength={5000}
        value={draft.content}
        disabled={action.busy}
        aria-invalid={isWrong(problems.content)}
        onChange={event => change({ content: event.target.value })} />
      <FieldProblem text={problems.content} />
    </label>

    <label>Hướng xử lý (không bắt buộc)
      <textarea
        rows={3}
        maxLength={2000}
        value={draft.followUp}
        disabled={action.busy}
        aria-invalid={isWrong(problems.followUp)}
        onChange={event => change({ followUp: event.target.value })} />
      <FieldProblem text={problems.followUp} />
    </label>

    <label>{fileLabel}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        onChange={event => {
          const nextFile = event.target.files?.[0] ?? null;
          setFile(nextFile);
          if (nextFile) setRemoveFile(false);
        }}
        aria-invalid={isWrong(problems.file)} />
      <FieldProblem text={problems.file} />
    </label>

    {edited?.file && !file && (
      <label className="workspace-check">
        <input
          type="checkbox"
          checked={removeFile}
          disabled={action.busy}
          onChange={event => setRemoveFile(event.target.checked)} />
        <span>Bỏ biên bản PDF hiện tại ({edited.file.name})</span>
      </label>
    )}

    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <UploadProgress />
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {mode === 'edit' ? 'Lưu thay đổi' : 'Lưu ghi nhận'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
