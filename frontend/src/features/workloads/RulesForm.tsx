import { useState } from 'react';
import type { FormEvent } from 'react';
import { nameNumber } from '../../shared/faculty-numbers';
import { FieldProblem, GroupProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
import { academicYearName } from '../../shared/semesters';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import { hasNothingToSave, readForm, readRules, ruleGroups, sizeCode, tierField } from './rule-form';
import type { RuleField, SizeTier } from './rule-form';
import type { RuleSheet } from './workloads-api';

export function RulesForm({ sheet, action, onDone, onCancel }: {
  sheet: RuleSheet; action: ReturnType<typeof useAction>; onDone: () => void; onCancel: () => void;
}) {
  const [form, setForm] = useState(() => readForm(sheet.rules));
  const { rules, problems: wrongNumbers } = readRules(form);
  const isEmpty = Object.keys(wrongNumbers).length === 0 && hasNothingToSave(sheet.rules, rules);
  const { form: formElement, problems, check } = useFormProblems<string>(isEmpty ? { form: 'Hãy nhập ít nhất một hệ số.' } : wrongNumbers);
  const releaseChanges = useUnsavedForm(form);

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;
    void action.run({
      path: '/faculty-rules', method: 'PUT', body: { academicYear: sheet.academicYear, version: sheet.version, rules },
      success: 'Đã lưu hệ số. Số mới hoặc đã sửa cần Trưởng khoa duyệt trước khi được dùng.', onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  const setValue = (code: string, value: string) => setForm(old => ({ ...old, values: { ...old.values, [code]: value } }));
  const setSizes = (sizes: SizeTier[]) => setForm(old => ({ ...old, sizes }));

  return <form className="workspace-panel workspace-form rules-form" ref={formElement} noValidate onSubmit={submit} aria-label="Nhập hệ số">
    <h2>{`Hệ số năm học ${academicYearName(sheet.academicYear)}`}</h2>
    <p className="workspace-hint">Để trống số chưa được quyết định. Khi sửa một số đã duyệt, số đó phải được duyệt lại và phần giờ liên quan hiện Chưa cấu hình cho đến lúc ấy.</p>
    {ruleGroups.map(({ name, note, fields }) => <fieldset key={name}>
      <legend>{name}</legend>
      <p className="workspace-hint">{note}</p>
      <div className="workspace-form-grid">
        {fields.filter(({ code }) => code !== sizeCode).map(field =>
          <NumberField key={field.code} field={field} value={form.values[field.code] ?? ''} problem={problems[field.code]} onChange={value => setValue(field.code, value)} />)}
      </div>
      {fields.some(({ code }) => code === sizeCode) && <SizeTiers sizes={form.sizes} problems={problems} onChange={setSizes} />}
    </fieldset>)}
    <GroupProblem text={problems.form} />
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>Lưu và gửi duyệt</button>
      <button className="workspace-button" type="button" onClick={cancel}>Hủy</button>
    </div>
  </form>;
}

function NumberField({ field: { code, unit, whole }, value, problem, onChange }: { field: RuleField; value: string; problem: string | undefined; onChange: (value: string) => void }) {
  return <label>{nameNumber(code)}{unit && ` (${unit})`}
    <input inputMode={whole ? 'numeric' : 'decimal'} autoComplete="off" value={value} aria-invalid={isWrong(problem)} onChange={event => onChange(event.target.value)} />
    <FieldProblem text={problem} />
  </label>;
}

/** Each tier ends where the next one starts, so only the start is entered. The first one always starts at 0. */
function SizeTiers({ sizes, problems, onChange }: { sizes: readonly SizeTier[]; problems: Problems; onChange: (sizes: SizeTier[]) => void }) {
  const change = (index: number, changes: Partial<SizeTier>) => onChange(sizes.map((size, at) => at === index ? { ...size, ...changes } : size));
  return <div className="size-tiers" role="group" aria-label="Hệ số sĩ số lớp">
    <span className="workspace-field-label">Hệ số sĩ số lớp</span>
    {sizes.map((size, index) => <div className="size-tier" key={index}>
      <label>Từ số sinh viên
        <input inputMode="numeric" autoComplete="off" value={size.from} disabled={index === 0} aria-invalid={isWrong(problems[tierField(index, 'from')])}
          onChange={event => change(index, { from: event.target.value })} />
        <FieldProblem text={problems[tierField(index, 'from')]} />
      </label>
      <label>Hệ số
        <input inputMode="decimal" autoComplete="off" value={size.value} aria-invalid={isWrong(problems[tierField(index, 'value')])}
          onChange={event => change(index, { value: event.target.value })} />
        <FieldProblem text={problems[tierField(index, 'value')]} />
      </label>
      {index > 0 && <button className="workspace-button" type="button" aria-label={`Xóa bậc sĩ số thứ ${index + 1}`} onClick={() => onChange(sizes.filter((_, at) => at !== index))}>Xóa</button>}
    </div>)}
    <button className="workspace-button" type="button" onClick={() => onChange([...sizes, { from: '', value: '' }])}>Thêm bậc sĩ số</button>
  </div>;
}
