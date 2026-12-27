import { useId, useState } from 'react';
import type { FormEvent } from 'react';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import { certificateKindLabels } from './lecturers-api';
import type { CertificateKind } from './lecturers-api';
import { checkQualification, textMaxLength } from './qualification-form';
import type { QualificationErrors, QualificationField, QualificationValues } from './qualification-form';
import { qualificationGroups } from './qualification-groups';
import type { QualificationGroup } from './qualification-groups';

export function QualificationForm({ group, initialValues, submitLabel, busy, onSubmit, onCancel }: {
  group: QualificationGroup;
  initialValues: QualificationValues;
  submitLabel: string;
  busy: boolean;
  onSubmit: (values: QualificationValues) => void;
  onCancel: () => void;
}) {
  const { noun, titleLabel, detailLabel } = qualificationGroups[group];
  const [values, setValues] = useState(initialValues);
  useUnsavedForm(values);
  const [errors, setErrors] = useState<QualificationErrors>({});

  function change(changes: Partial<QualificationValues>) {
    setValues(current => ({ ...current, ...changes }));
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const found = checkQualification(values, noun, new Date().getFullYear());
    setErrors(found);
    const [firstWrongField] = Object.keys(found);
    if (!firstWrongField) return onSubmit(values);
    const field = event.currentTarget.elements.namedItem(firstWrongField);
    if (field instanceof HTMLElement) field.focus();
  }

  const fieldProps = (name: QualificationField) => ({
    name,
    value: values[name],
    error: errors[name],
    onChange: (value: string) => change({ [name]: value }),
  });

  return <form className="workspace-form lecturer-form" aria-label={submitLabel} noValidate onSubmit={submit}>
    <div className="qualification-fields">
      <TextField label={titleLabel} autoFocus {...fieldProps('title')} />
      {group === 'education'
        ? <TextField label={`${detailLabel} (không bắt buộc)`} {...fieldProps('fieldOfStudy')} />
        : <label>{detailLabel}
          <select value={values.kind} onChange={event => change({ kind: event.target.value as CertificateKind })}>
            {Object.entries(certificateKindLabels).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
          </select>
        </label>}
      <TextField label="Nơi cấp" {...fieldProps('issuer')} />
      <TextField label="Năm cấp" numeric {...fieldProps('issuedYear')} />
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>{submitLabel}</button>
      <button className="workspace-button" type="button" disabled={busy} onClick={() => { if (confirmLeaving()) onCancel(); }}>Hủy</button>
    </div>
  </form>;
}

function TextField({ label, name, value, error, numeric, autoFocus, onChange }: {
  label: string;
  name: QualificationField;
  value: string;
  error: string | undefined;
  numeric?: boolean;
  autoFocus?: boolean;
  onChange: (value: string) => void;
}) {
  const errorId = useId();
  return <div className="workspace-field">
    <label>{label}
      <input name={name} value={value} autoFocus={autoFocus} autoComplete="off"
        inputMode={numeric ? 'numeric' : undefined} maxLength={numeric ? 4 : textMaxLength}
        aria-invalid={error ? true : undefined} aria-describedby={error ? errorId : undefined}
        onChange={event => onChange(event.target.value)} />
    </label>
    {error && <p className="workspace-field-error" id={errorId}>{error}</p>}
  </div>;
}
