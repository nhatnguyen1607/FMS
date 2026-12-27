import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { todayText } from '../../shared/semesters';
import { confirmLeaving, useUnsavedChanges } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { ConferenceDetail, CreateResult } from './student-research-api';
import {
  conferenceDraftOf,
  conferenceFormBody,
  emptyConferenceDraft,
  findConferenceProblem,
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
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);
  const releaseChanges = useUnsavedChanges(isConferenceDirty(initialDraft, draft, file));

  function change(changes: Partial<ConferenceDraft>) {
    setDraft(old => ({ ...old, ...changes }));
    setProblem('');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const nextProblem = findConferenceProblem(draft, today, file, mode);
    setProblem(nextProblem);
    if (nextProblem) return;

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

  return <form className="workspace-panel workspace-form sr-form" noValidate onSubmit={submit}>
    <h2>{mode === 'edit' ? 'Sửa kế hoạch hội thảo' : 'Lập kế hoạch hội thảo'}</h2>

    <label>Tên hội thảo
      <input
        type="text"
        maxLength={300}
        value={draft.name}
        disabled={action.busy}
        placeholder="Nhập tên hội thảo khoa học"
        onChange={event => change({ name: event.target.value })} />
    </label>

    <div className="workspace-form-grid">
      <label>Ngày tổ chức
        <DateInput
          min={today}
          value={draft.heldOn}
          disabled={action.busy}
          onChange={day => change({ heldOn: day })} />
      </label>
      <label>Địa điểm
        <input
          type="text"
          maxLength={200}
          value={draft.place}
          disabled={action.busy}
          placeholder="Nhập địa điểm tổ chức"
          onChange={event => change({ place: event.target.value })} />
      </label>
    </div>

    <label>{fileLabel}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        onChange={event => {
          setFile(event.target.files?.[0] ?? null);
          setProblem('');
        }} />
    </label>

    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    {sent && !problem && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}

    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {mode === 'edit' ? 'Lưu thay đổi' : 'Lưu kế hoạch'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
