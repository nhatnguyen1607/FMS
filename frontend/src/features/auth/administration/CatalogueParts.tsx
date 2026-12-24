import type { FormEvent, ReactNode, RefObject } from 'react';

/** The name form beside a catalogue table: adds an entry, or renames the one that is being edited. */
export function NameForm({ noun, editing, name, inputRef, busy, children, onNameChange, onSubmit, onCancel }: {
  noun: string;
  editing: boolean;
  name: string;
  inputRef: RefObject<HTMLInputElement | null>;
  busy: boolean;
  children?: ReactNode;
  onNameChange: (name: string) => void;
  onSubmit: () => void;
  onCancel: () => void;
}) {
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSubmit();
  }

  return <form className="workspace-panel workspace-form" onSubmit={submit}>
    <h2>{editing ? `Sửa tên ${noun}` : `Thêm ${noun}`}</h2>
    {children}
    <label>Tên {noun}
      <input ref={inputRef} value={name} onChange={event => onNameChange(event.target.value)} maxLength={150} minLength={2} required />
    </label>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>{editing ? 'Lưu thay đổi' : `Thêm ${noun}`}</button>
      {editing && <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>}
    </div>
  </form>;
}

export function RowActions({ name, busy, onEdit, onDelete }: { name: string; busy: boolean; onEdit: () => void; onDelete: () => void }) {
  return <div className="workspace-inline">
    <button className="workspace-button workspace-edit" type="button" onClick={onEdit} disabled={busy} aria-label={`Sửa ${name}`}>Sửa</button>
    <button className="workspace-button workspace-danger" type="button" onClick={onDelete} disabled={busy} aria-label={`Xóa ${name}`}>Xóa</button>
  </div>;
}
