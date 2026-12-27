import { useState } from 'react';
import type { FormEvent } from 'react';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { NamedRef, RoomDetail } from './labs-api';
import {
  emptyRoomDraft,
  roomCreateBody,
  roomDraftOf,
  roomEditBody,
  checkRoom,
} from './labs-forms';
import type { RoomDraft } from './labs-forms';

export function RoomForm({ mode, edited, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  edited?: RoomDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onCancel: () => void;
}) {
  const isCreate = mode === 'create';
  const faculties = useServerData<NamedRef[]>(isCreate ? '/faculties' : null);
  const [draft, setDraft] = useState<RoomDraft>(() => (edited ? roomDraftOf(edited) : emptyRoomDraft()));
  const { form, problems, check } = useFormProblems(checkRoom(draft, mode));
  const releaseChanges = useUnsavedForm(draft);
  const [sent, setSent] = useState(false);

  function change(changes: Partial<RoomDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;
    setSent(true);
    void action.run({
      path: edited ? `/labs/rooms/${edited.id}` : '/labs/rooms',
      method: edited ? 'PUT' : 'POST',
      body: edited ? roomEditBody(draft, edited.version) : roomCreateBody(draft),
      success: edited ? 'Đã cập nhật thông tin phòng Lab.' : 'Đã thêm phòng Lab.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-panel workspace-form lab-form" ref={form} noValidate onSubmit={submit}>
    <h2>{isCreate ? 'Thêm phòng Lab' : 'Sửa thông tin phòng Lab'}</h2>
    {isCreate && <>
      <SourceErrors sources={[faculties]} />
      {!faculties.data && faculties.loading && <LoadingPanel />}
    </>}
    <div className="workspace-form-grid">
      {isCreate ? <label>Khoa
        <select value={draft.facultyId} aria-invalid={isWrong(problems.facultyId)} disabled={action.busy || faculties.loading} onChange={event => change({ facultyId: event.target.value })}>
          <option value="">Chọn Khoa</option>
          {(faculties.data ?? []).map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
        </select>
        <FieldProblem text={problems.facultyId} />
      </label> : <label>Khoa
        <input type="text" value={edited?.faculty.name ?? ''} disabled />
      </label>}
      <label>Mã phòng
        <input
          type="text"
          maxLength={50}
          value={draft.code}
          disabled={!isCreate || action.busy}
          aria-invalid={isWrong(problems.code)}
          onChange={event => change({ code: event.target.value })} />
        <FieldProblem text={problems.code} />
      </label>
      <label>Tên phòng
        <input
          type="text"
          maxLength={150}
          value={draft.name}
          disabled={action.busy}
          aria-invalid={isWrong(problems.name)}
          onChange={event => change({ name: event.target.value })} />
        <FieldProblem text={problems.name} />
      </label>
      <label>Sức chứa (chỗ)
        <input
          type="number"
          min={1}
          step={1}
          inputMode="numeric"
          value={draft.capacity}
          disabled={action.busy}
          aria-invalid={isWrong(problems.capacity)}
          onChange={event => change({ capacity: event.target.value })} />
        <FieldProblem text={problems.capacity} />
      </label>
    </div>
    {!isCreate && <p className="workspace-hint">Mã phòng và Khoa không thể thay đổi sau khi tạo vì thời khóa biểu tra cứu phòng theo mã.</p>}
    <label className="workspace-check">
      <input
        type="checkbox"
        checked={draft.inUse}
        disabled={action.busy}
        onChange={event => change({ inUse: event.target.checked })} />
      <span>Đang dùng</span>
    </label>
    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {isCreate ? 'Thêm phòng' : 'Lưu thay đổi'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
