import { useEffect, useRef, useState } from 'react';
import type { FormEvent, ReactNode, Ref } from 'react';
import { UploadProgress } from './UploadProgress';
import { confirmLeaving, useUnsavedForm } from './unsaved-changes';

/** Opens above the page. The browser keeps the focus inside and closes it with Escape. */
export function Dialog({ heading, error, canLeave = confirmLeaving, onClose, children }: {
  heading: string; error?: string; canLeave?: () => boolean; onClose: () => void; children: ReactNode;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => dialog.current?.showModal(), []);
  return <dialog className="workspace-dialog" ref={dialog} aria-label={heading} onClose={onClose}
    onCancel={event => { if (!canLeave()) event.preventDefault(); }}>
    <h2>{heading}</h2>
    {children}
    {error && <p className="workspace-notice tone-danger" role="alert">{error}</p>}
  </dialog>;
}

export function ConfirmDialog({ heading, children, confirmLabel, danger, error, busy, onConfirm, onClose }: {
  heading: string; children: ReactNode; confirmLabel: string; danger?: boolean; error?: string; busy: boolean; onConfirm: () => void; onClose: () => void;
}) {
  // Nothing is typed here. A form behind the dialog stays as it is.
  return <Dialog heading={heading} error={error} canLeave={() => true} onClose={onClose}>
    {children}
    <div className="workspace-inline">
      <button className={`workspace-button ${danger ? 'workspace-danger' : 'workspace-primary'}`} type="button" disabled={busy} onClick={onConfirm}>{confirmLabel}</button>
      <button className="workspace-button" type="button" onClick={onClose}>Hủy</button>
    </div>
  </Dialog>;
}

export function FormDialog({ heading, confirmLabel, busy, error, problem = '', formRef, onSubmit, onClose, children }: {
  heading: string; confirmLabel: string; busy: boolean; error: string; problem?: string; formRef?: Ref<HTMLFormElement>; onSubmit: () => void; onClose: () => void; children: ReactNode;
}) {
  function submit(event: FormEvent) {
    event.preventDefault();
    onSubmit();
  }

  return <Dialog heading={heading} error={problem ? '' : error} onClose={onClose}>
    <form className="workspace-form" ref={formRef} noValidate onSubmit={submit}>
      {children}
      {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
      <UploadProgress />
      <div className="workspace-inline">
        <button className="workspace-button workspace-primary" type="submit" disabled={busy}>{confirmLabel}</button>
        <button className="workspace-button" type="button" onClick={() => { if (confirmLeaving()) onClose(); }}>Hủy</button>
      </div>
    </form>
  </Dialog>;
}

const shortestReason = 2;
const longestReason = 500;

export function ReasonDialog({ heading, children, label, initialReason = '', confirmLabel, danger, error: refusal, busy, onConfirm, onClose }: {
  heading: string; children: ReactNode; label: string; initialReason?: string; confirmLabel: string; danger?: boolean; error?: string; busy: boolean;
  onConfirm: (reason: string) => void; onClose: () => void;
}) {
  const [reason, setReason] = useState(initialReason);
  const [error, setError] = useState('');
  const releaseChanges = useUnsavedForm(busy ? initialReason : reason);

  function submit(event: FormEvent) {
    event.preventDefault();
    const text = reason.trim();
    if (text.length < shortestReason) return setError(`Hãy nhập ${label.toLocaleLowerCase('vi-VN')}.`);
    releaseChanges();
    onConfirm(text);
  }

  return <Dialog heading={heading} error={refusal} onClose={onClose}>
    {children}
    <form className="workspace-form" noValidate onSubmit={submit}>
      <label>{label} (bắt buộc)
        <textarea rows={4} value={reason} maxLength={longestReason} autoFocus aria-invalid={error ? true : undefined}
          onChange={event => { setReason(event.target.value); setError(''); }} />
      </label>
      {error && <p className="workspace-field-error" role="alert">{error}</p>}
      <div className="workspace-inline">
        <button className={`workspace-button ${danger ? 'workspace-danger' : 'workspace-primary'}`} type="submit" disabled={busy}>{confirmLabel}</button>
        <button className="workspace-button" type="button" onClick={() => { if (confirmLeaving()) onClose(); }}>Đóng</button>
      </div>
    </form>
  </Dialog>;
}
