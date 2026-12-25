import { useEffect, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { formatNumber } from '../../shared/format-number';
import { StatusBadge } from '../../shared/StatusBadge';
import { planStatuses } from './teaching-api';
import type { ClassSession, PlanStatus, PlanTotals, Semester } from './teaching-api';
import { describePeriods, notConfigured, semesterName, weekdayName } from './timetable';

export function PlanStatusBadge({ status }: { status: PlanStatus }) {
  const { label, tone } = planStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

export function Hours({ value }: { value: number | null }) {
  return value === null ? <span className="workspace-muted">{notConfigured}</span> : <>{formatNumber(value)}</>;
}

/** Only assigned classes count, so a plan without any has no hours yet rather than 0. */
export function PlanHours({ totals: { lecturers, hours } }: { totals: PlanTotals }) {
  return lecturers === 0 ? <span className="workspace-muted">—</span> : <Hours value={hours} />;
}

export function SessionList({ sessions }: { sessions: ClassSession[] }) {
  return <ul className="session-list">
    {sessions.map(session => <li key={`${session.weekday}-${session.firstPeriod}`}>
      <strong>{weekdayName(session.weekday)}</strong>, {describePeriods(session)}, <span className="session-room">phòng {session.room}</span>
    </li>)}
  </ul>;
}

export function SemesterFilter({ semesters, value, allLabel, onChange }: {
  semesters: readonly Semester[];
  value: string;
  allLabel?: string;
  onChange: (semesterId: string) => void;
}) {
  return <label>Học kỳ
    <select value={value} onChange={event => onChange(event.target.value)}>
      {allLabel && <option value="">{allLabel}</option>}
      {semesters.map(({ id, code }) => <option value={id} key={id}>{semesterName(code)}</option>)}
    </select>
  </label>;
}

/** Opens above the page. The browser keeps the focus inside and closes it with Escape. */
function Dialog({ heading, onClose, children }: { heading: string; onClose: () => void; children: ReactNode }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => dialog.current?.showModal(), []);
  return <dialog className="teaching-dialog" ref={dialog} aria-label={heading} onClose={onClose}>
    <h2>{heading}</h2>
    {children}
  </dialog>;
}

export function ConfirmDialog({ heading, children, confirmLabel, busy, onConfirm, onClose }: {
  heading: string; children: ReactNode; confirmLabel: string; busy: boolean; onConfirm: () => void; onClose: () => void;
}) {
  return <Dialog heading={heading} onClose={onClose}>
    {children}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={onConfirm}>{confirmLabel}</button>
      <button className="workspace-button" type="button" onClick={onClose}>Hủy</button>
    </div>
  </Dialog>;
}

const shortestReason = 2;
const longestReason = 500;

export function ReasonDialog({ heading, children, label, initialReason = '', confirmLabel, danger, busy, onConfirm, onClose }: {
  heading: string; children: ReactNode; label: string; initialReason?: string; confirmLabel: string; danger?: boolean; busy: boolean;
  onConfirm: (reason: string) => void; onClose: () => void;
}) {
  const [reason, setReason] = useState(initialReason);
  const [error, setError] = useState('');

  function submit(event: FormEvent) {
    event.preventDefault();
    const text = reason.trim();
    if (text.length < shortestReason) return setError(`Hãy nhập ${label.toLocaleLowerCase('vi-VN')}.`);
    onConfirm(text);
  }

  return <Dialog heading={heading} onClose={onClose}>
    {children}
    <form className="workspace-form" noValidate onSubmit={submit}>
      <label>{label} (bắt buộc)
        <textarea rows={4} value={reason} maxLength={longestReason} autoFocus aria-invalid={error ? true : undefined}
          onChange={event => { setReason(event.target.value); setError(''); }} />
      </label>
      {error && <p className="workspace-field-error" role="alert">{error}</p>}
      <div className="workspace-inline">
        <button className={`workspace-button ${danger ? 'workspace-danger' : 'workspace-primary'}`} type="submit" disabled={busy}>{confirmLabel}</button>
        <button className="workspace-button" type="button" onClick={onClose}>Hủy</button>
      </div>
    </form>
  </Dialog>;
}
