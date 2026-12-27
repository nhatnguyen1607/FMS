import { useEffect, useRef, useState } from 'react';
import { findTypedDayProblem, readTypedDay, shapeTypedDay } from './date-input';
import { FieldProblem, isWrong } from './form-problems';
import { Icon } from './Icons';
import { formatDay } from './semesters';
import './DateInput.css';

/**
 * A day as day/month/year in every browser. The field of the browser follows its own language and may put the month first.
 * `value` is `yyyy-mm-dd`. It is empty until the day is complete, so a form never sends a day that is not on the screen.
 */
export function DateInput({ value, min, max, disabled, problem, onChange }: {
  value: string; min?: string; max?: string; disabled?: boolean; problem?: string; onChange: (day: string) => void;
}) {
  const [text, setText] = useState(value && formatDay(value));
  const [left, setLeft] = useState(false);
  const field = useRef<HTMLInputElement>(null);
  const picker = useRef<HTMLInputElement>(null);
  // The form may set or clear the day itself.
  const shown = readTypedDay(text) === value ? text : value && formatDay(value);
  const typedProblem = findTypedDayProblem(shown);
  const isIncomplete = typedProblem !== '';
  const shownProblem = left ? typedProblem : '';

  // Saving now would drop what the person typed, so the form waits for a complete day.
  useEffect(() => {
    const form = field.current?.form;
    if (!form || !isIncomplete) return;
    function hold(event: SubmitEvent) {
      event.preventDefault();
      event.stopPropagation();
      setLeft(true);
      field.current?.focus();
    }
    form.addEventListener('submit', hold);
    return () => form.removeEventListener('submit', hold);
  }, [isIncomplete]);

  function change(typed: string) {
    const next = shapeTypedDay(typed);
    setText(next);
    setLeft(false);
    if (readTypedDay(next) !== value) onChange(readTypedDay(next));
  }

  return <>
    <span className="date-input">
      <input ref={field} type="text" inputMode="numeric" autoComplete="off" placeholder="ngày/tháng/năm" value={shown} disabled={disabled}
        aria-invalid={Boolean(shownProblem) || isWrong(problem)} onChange={event => change(event.target.value)} onBlur={() => setLeft(true)} />
      {/* The calendar only repeats what the field does, so the keyboard and screen readers pass it. */}
      <button className="date-input-open" type="button" tabIndex={-1} aria-hidden="true" disabled={disabled}
        onClick={() => picker.current?.showPicker()}><Icon name="calendar" size={18} /></button>
      <input className="date-input-picker" ref={picker} type="date" tabIndex={-1} aria-hidden="true" value={value} min={min} max={max}
        disabled={disabled} onChange={event => change(event.target.value && formatDay(event.target.value))} />
    </span>
    {shownProblem ? <span className="workspace-field-error" role="alert">{shownProblem}</span> : <FieldProblem text={problem} />}
  </>;
}
