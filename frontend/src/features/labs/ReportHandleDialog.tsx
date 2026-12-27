import { useState } from 'react';
import { FormDialog } from '../../shared/Dialogs';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { equipmentConditionLabels } from '../../shared/lab-words';
import { nameWithCode } from '../../shared/names';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { EquipmentCondition, ReportItem } from './labs-api';
import { checkReportHandle, reportFinishBody, reportStartBody } from './labs-forms';

export function ReportHandleDialog({ mode, report, action, onDone, onClose }: {
  mode: 'start' | 'finish';
  report: ReportItem;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [condition, setCondition] = useState<EquipmentCondition | ''>(mode === 'finish' ? '' : report.equipment.condition);
  const [outcome, setOutcome] = useState('');
  const { form, problems, check } = useFormProblems(checkReportHandle(mode, condition, outcome));
  const releaseChanges = useUnsavedForm({ condition, outcome });
  const [sent, setSent] = useState(false);

  function submit() {
    if (!check() || condition === '') return;
    setSent(true);
    void action.run({
      path: `/labs/reports/${report.id}/${mode}`,
      method: 'POST',
      body: mode === 'finish'
        ? reportFinishBody(condition, outcome, report.version)
        : reportStartBody(condition, report.version),
      success: mode === 'finish' ? 'Đã hoàn thành phiếu báo hỏng.' : 'Đã nhận xử lý phiếu báo hỏng.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading={mode === 'finish' ? 'Hoàn thành phiếu báo hỏng' : 'Nhận xử lý phiếu báo hỏng'}
    confirmLabel={mode === 'finish' ? 'Hoàn thành' : 'Nhận xử lý'}
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p>Thiết bị: <strong>{nameWithCode(report.equipment.name, report.equipment.code)}</strong> · {nameWithCode(report.room.name, report.room.code)}</p>
    <label>Tình trạng thiết bị
      <select
        value={condition}
        disabled={action.busy}
        aria-invalid={isWrong(problems.condition)}
        onChange={event => setCondition(event.target.value as EquipmentCondition | '')}>
        {mode === 'finish' && <option value="">Chọn tình trạng</option>}
        <option value="WORKING">{equipmentConditionLabels.WORKING}</option>
        <option value="BROKEN">{equipmentConditionLabels.BROKEN}</option>
      </select>
      <FieldProblem text={problems.condition} />
    </label>
    {mode === 'finish' && (
      <label>Kết quả xử lý (bắt buộc)
        <textarea
          rows={4}
          maxLength={2000}
          autoFocus
          disabled={action.busy}
          aria-invalid={isWrong(problems.outcome)}
          value={outcome}
          onChange={event => setOutcome(event.target.value)} />
        <FieldProblem text={problems.outcome} />
      </label>
    )}
  </FormDialog>;
}
