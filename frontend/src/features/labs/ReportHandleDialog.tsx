import { useState } from 'react';
import { FormDialog } from '../../shared/Dialogs';
import { equipmentConditionLabels } from '../../shared/lab-words';
import { nameWithCode } from '../../shared/names';
import type { useAction } from '../../shared/use-action';
import type { EquipmentCondition, ReportItem } from './labs-api';
import { findReportOutcomeProblem, reportFinishBody, reportStartBody } from './labs-forms';

export function ReportHandleDialog({ mode, report, action, onDone, onClose }: {
  mode: 'start' | 'finish';
  report: ReportItem;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [condition, setCondition] = useState<EquipmentCondition | ''>(mode === 'finish' ? '' : report.equipment.condition);
  const [outcome, setOutcome] = useState('');
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  function submit() {
    if (condition === '') {
      setProblem('Hãy chọn tình trạng thiết bị sau khi xử lý.');
      return;
    }
    if (mode === 'finish') {
      const nextProblem = findReportOutcomeProblem(outcome);
      setProblem(nextProblem);
      if (nextProblem) return;
    }
    setSent(true);
    void action.run({
      path: `/labs/reports/${report.id}/${mode}`,
      method: 'POST',
      body: mode === 'finish'
        ? reportFinishBody(condition, outcome, report.version)
        : reportStartBody(condition, report.version),
      success: mode === 'finish' ? 'Đã hoàn thành phiếu báo hỏng.' : 'Đã nhận xử lý phiếu báo hỏng.',
      onSuccess: onDone,
    });
  }

  return <FormDialog
    heading={mode === 'finish' ? 'Hoàn thành phiếu báo hỏng' : 'Nhận xử lý phiếu báo hỏng'}
    confirmLabel={mode === 'finish' ? 'Hoàn thành' : 'Nhận xử lý'}
    busy={action.busy}
    error={sent ? action.error : ''}
    problem={problem}
    onSubmit={submit}
    onClose={onClose}>
    <p>Thiết bị: <strong>{nameWithCode(report.equipment.name, report.equipment.code)}</strong> · {nameWithCode(report.room.name, report.room.code)}</p>
    <label>Tình trạng thiết bị
      <select
        value={condition}
        disabled={action.busy}
        onChange={event => { setCondition(event.target.value as EquipmentCondition | ''); setProblem(''); }}>
        {mode === 'finish' && <option value="">Chọn tình trạng</option>}
        <option value="WORKING">{equipmentConditionLabels.WORKING}</option>
        <option value="BROKEN">{equipmentConditionLabels.BROKEN}</option>
      </select>
    </label>
    {mode === 'finish' && (
      <label>Kết quả xử lý (bắt buộc)
        <textarea
          rows={4}
          maxLength={2000}
          autoFocus
          disabled={action.busy}
          aria-invalid={problem ? true : undefined}
          value={outcome}
          onChange={event => { setOutcome(event.target.value); setProblem(''); }} />
      </label>
    )}
  </FormDialog>;
}
