import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { todayText } from '../../shared/semesters';
import { confirmLeaving, useUnsavedChanges } from '../../shared/unsaved-changes';
import { UploadProgress } from '../../shared/UploadProgress';
import type { useAction } from '../../shared/use-action';
import type { ConferenceDetail, CreateResult } from './student-research-api';
import {
  checkConference,
  conferenceDraftOf,
  conferenceFormBody,
  emptyConferenceDraft,
  isConferenceDirty,
} from './student-research-forms';
import type { ConferenceDraft } from './student-research-forms';

export function ConferenceForm({ mode, edited, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  edited?: ConferenceDetail;
  action: ReturnType<typeof useAction>;
  onDone: (id: string) => void;
  onCancel: () => void;
}) {
  const today = todayText();
  const [initialDraft] = useState<ConferenceDraft>(() => (
    edited ? conferenceDraftOf(edited) : emptyConferenceDraft()
  ));
  const [draft, setDraft] = useState<ConferenceDraft>(initialDraft);
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkConference(draft, today, file, mode));
  const [sent, setSent] = useState(false);
  const releaseChanges = useUnsavedChanges(isConferenceDirty(initialDraft, draft, file));

  function change(changes: Partial<ConferenceDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;

    const body = conferenceFormBody(draft, { mode, file, version: edited?.version });
    setSent(true);
    if (edited) {
      void action.run({
        path: `/conferences/${edited.id}`,
        method: 'PUT',
        body,
        success: 'Đã cập nhật kế hoạch hội thảo và gửi duyệt lại.',
        onSuccess: () => {
          releaseChanges();
          onDone(edited.id);
        },
      });
      return;
    }
    void action.run<CreateResult>({
      path: '/conferences',
      method: 'POST',
      body,
      success: 'Đã lập kế hoạch hội thảo khoa học.',
      onSuccess: result => {
        releaseChanges();
        onDone(result.id);
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  const fileLabel = mode === 'edit' && edited?.planFile
    ? `Kế hoạch hội thảo mới (PDF, tối đa 20 MB), bỏ trống để giữ ${edited.planFile.name}`
    : 'Kế hoạch hội thảo (PDF, tối đa 20 MB)';

  return <form className="workspace-panel workspace-form sr-form" ref={form} noValidate onSubmit={submit}>
    <h2>{mode === 'edit' ? 'Sửa kế hoạch hội thảo' : 'Lập kế hoạch hội thảo'}</h2>

    <label>Tên hội thảo
      <input
        type="text"
        maxLength={300}
        value={draft.name}
        disabled={action.busy}
        placeholder="Nhập tên hội thảo khoa học"
        aria-invalid={isWrong(problems.name)}
        onChange={event => change({ name: event.target.value })} />
      <FieldProblem text={problems.name} />
    </label>

    <div className="workspace-form-grid">
      <label>Ngày tổ chức
        <DateInput
          min={today}
          value={draft.heldOn}
          disabled={action.busy}
          problem={problems.heldOn}
          onChange={day => change({ heldOn: day })} />
      </label>
      <label>Địa điểm
        <input
          type="text"
          maxLength={200}
          value={draft.place}
          disabled={action.busy}
          placeholder="Nhập địa điểm tổ chức"
          aria-invalid={isWrong(problems.place)}
          onChange={event => change({ place: event.target.value })} />
        <FieldProblem text={problems.place} />
      </label>
    </div>

    <label>{fileLabel}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        onChange={event => setFile(event.target.files?.[0] ?? null)}
        aria-invalid={isWrong(problems.file)} />
      <FieldProblem text={problems.file} />
    </label>

    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <UploadProgress />
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {mode === 'edit' ? 'Lưu thay đổi' : 'Lưu kế hoạch'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
