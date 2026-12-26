import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { SemesterFilter } from '../../shared/SemesterFilter';
import type { Semester } from '../../shared/semesters';
import type { useAction } from '../../shared/use-action';
import { milestoneNames } from './theses-api';
import type { ThesisOptions } from './theses-api';
import { checkDates, emptyDates } from './thesis-forms';

export type TermFormProps = {
  semesters: Semester[]; options: ThesisOptions; initialSemesterId: string; action: ReturnType<typeof useAction>;
  onDone: (semesterId: string) => void; onCancel: () => void;
};

export function DateFields({ dates, onChange }: { dates: readonly string[]; onChange: (dates: string[]) => void }) {
  return <fieldset className="milestone-dates">
    <legend>Hạn của bốn mốc</legend>
    {milestoneNames.map((name, index) => <label key={name}>{name}
      <DateInput value={dates[index]} min={index > 0 ? dates[index - 1] : undefined}
        onChange={day => onChange(dates.map((date, position) => position === index ? day : date))} />
    </label>)}
  </fieldset>;
}

/** The dates belong to all theses of a semester, so they are only offered once there is one. */
export function DeadlinesForm({ semesters, options, initialSemesterId, action, onDone, onCancel }: TermFormProps) {
  const setDates = (semesterId: string) => options.deadlines.find(deadline => deadline.semesterId === semesterId)?.dates;
  const [semesterId, setSemesterId] = useState(initialSemesterId);
  const [dates, setTypedDates] = useState<readonly string[]>(setDates(initialSemesterId) ?? emptyDates);
  const [error, setError] = useState('');
  const hasTheses = setDates(semesterId) !== undefined;

  function chooseSemester(id: string) {
    setSemesterId(id);
    setTypedDates(setDates(id) ?? emptyDates);
    setError('');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const problem = checkDates(dates);
    setError(problem);
    if (problem) return;
    void action.run({
      path: '/theses/deadlines', method: 'PUT', body: { semesterId, dates }, success: 'Đã đặt hạn cho các mốc chưa hoàn thành.',
      onSuccess: () => onDone(semesterId),
    });
  }

  return <form className="workspace-panel workspace-form thesis-form" noValidate onSubmit={submit}>
    <h2>Đặt hạn các mốc</h2>
    <div className="workspace-form-grid">
      <SemesterFilter semesters={semesters} value={semesterId} onChange={chooseSemester} />
    </div>
    {hasTheses
      ? <>
        <DateFields dates={dates} onChange={setTypedDates} />
        <p className="workspace-hint">Áp dụng cho mọi khóa luận đang thực hiện của Khoa trong học kỳ. Mốc đã hoàn thành giữ hạn cũ.</p>
      </>
      : <p className="workspace-notice tone-warning">Học kỳ này chưa có khóa luận. Bạn sẽ nhập hạn khi đăng ký khóa luận đầu tiên.</p>}
    {error && <p className="workspace-field-error" role="alert">{error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy || !hasTheses}>Lưu hạn</button>
      <button className="workspace-button" type="button" onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
