import { useId, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { formatNumber } from '../../shared/format-number';
import { missingValue } from '../../shared/ProfileParts';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import type { ProfileChange } from './LecturerProfileScreen';
import type { LecturerProfile } from './lecturers-api';
import { ProfileSection } from './ProfileSection';
import { researchMaxLength } from './qualification-form';

export function ResearchSection({ lecturer, busy, onSave }: {
  lecturer: LecturerProfile;
  busy: boolean;
  onSave: (change: ProfileChange) => void;
}) {
  const [editing, setEditing] = useState(false);
  const section = useRef<HTMLElement>(null);

  function close() {
    setEditing(false);
    section.current?.focus();
  }

  function save(researchInterests: string) {
    onSave({ path: '/research', method: 'PUT', body: { researchInterests }, success: 'Đã cập nhật hướng nghiên cứu.', onSuccess: close });
  }

  const canOpen = lecturer.canEdit && !editing;
  return <ProfileSection ref={section} className="is-research" heading="Hướng nghiên cứu" icon="research"
    action={canOpen && <button className="workspace-button workspace-edit" type="button" disabled={busy}
      aria-label="Sửa hướng nghiên cứu" onClick={() => setEditing(true)}>Sửa</button>}>
    {editing
      ? <ResearchForm text={lecturer.researchInterests ?? ''} busy={busy} onSubmit={save} onCancel={close} />
      : <p className={`lecturer-research${lecturer.researchInterests ? '' : ' workspace-muted'}`}>
        {lecturer.researchInterests ?? `${missingValue}${lecturer.canEdit ? '. Chọn Sửa để nhập hướng nghiên cứu.' : ''}`}
      </p>}
  </ProfileSection>;
}

function ResearchForm({ text, busy, onSubmit, onCancel }: {
  text: string;
  busy: boolean;
  onSubmit: (text: string) => void;
  onCancel: () => void;
}) {
  const [value, setValue] = useState(text);
  const countId = useId();
  useUnsavedForm(value);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSubmit(value.trim());
  }

  return <form className="workspace-form lecturer-form" aria-label="Sửa hướng nghiên cứu" onSubmit={submit}>
    <div className="workspace-field">
      <label>Các hướng nghiên cứu
        <textarea autoFocus rows={6} value={value} maxLength={researchMaxLength} aria-describedby={countId} onChange={event => setValue(event.target.value)} />
      </label>
      <p className="workspace-hint workspace-tabular" id={countId}>{formatNumber(value.length)} / {formatNumber(researchMaxLength)} ký tự</p>
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>Lưu thay đổi</button>
      <button className="workspace-button" type="button" disabled={busy} onClick={() => { if (confirmLeaving()) onCancel(); }}>Hủy</button>
    </div>
  </form>;
}
