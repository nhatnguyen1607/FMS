import { useState } from 'react';
import type { FormEvent } from 'react';
import { useServerData } from '../../shared/server-data';
import type { useAction } from '../../shared/use-action';
import type { NamedRef, RoomDetail } from './labs-api';
import {
  emptyRoomDraft,
  findRoomProblem,
  roomCreateBody,
  roomDraftOf,
  roomEditBody,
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
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  function change(changes: Partial<RoomDraft>) {
    setDraft(old => ({ ...old, ...changes }));
    setProblem('');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const nextProblem = findRoomProblem(draft, mode);
    setProblem(nextProblem);
    if (nextProblem) return;
    setSent(true);
    void action.run({
      path: edited ? `/labs/rooms/${edited.id}` : '/labs/rooms',
      method: edited ? 'PUT' : 'POST',
      body: edited ? roomEditBody(draft, edited.version) : roomCreateBody(draft),
      success: edited ? 'Đã cập nhật thông tin phòng Lab.' : 'Đã thêm phòng Lab.',
      onSuccess: onDone,
    });
  }

  return <form className="workspace-panel workspace-form lab-form" noValidate onSubmit={submit}>
    <h2>{isCreate ? 'Thêm phòng Lab' : 'Sửa thông tin phòng Lab'}</h2>
    <div className="workspace-form-grid">
      {isCreate ? <label>Khoa
        <select value={draft.facultyId} disabled={action.busy} onChange={event => change({ facultyId: event.target.value })}>
          <option value="">Chọn Khoa</option>
          {(faculties.data ?? []).map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
        </select>
      </label> : <label>Khoa
        <input type="text" value={edited?.faculty.name ?? ''} disabled />
      </label>}
      <label>Mã phòng
        <input
          type="text"
          maxLength={50}
          value={draft.code}
          disabled={!isCreate || action.busy}
          onChange={event => change({ code: event.target.value })} />
      </label>
      <label>Tên phòng
        <input
          type="text"
          maxLength={150}
          value={draft.name}
          disabled={action.busy}
          onChange={event => change({ name: event.target.value })} />
      </label>
      <label>Sức chứa (chỗ)
        <input
          type="number"
          min={1}
          step={1}
          inputMode="numeric"
          value={draft.capacity}
          disabled={action.busy}
          onChange={event => change({ capacity: event.target.value })} />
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
    {faculties.error && <p className="workspace-notice tone-danger" role="alert">{faculties.error}</p>}
    {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
    {sent && !problem && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {isCreate ? 'Thêm phòng' : 'Lưu thay đổi'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
