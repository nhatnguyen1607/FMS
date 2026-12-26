import { useState } from 'react';
import { FormDialog } from '../../shared/Dialogs';
import { nameWithCode } from '../../shared/names';
import type { useAction } from '../../shared/use-action';
import type { EquipmentItem } from './labs-api';
import { findReportDescriptionProblem, reportCreateBody } from './labs-forms';

export function ReportCreateDialog({ equipment, action, onDone, onClose }: {
  equipment: EquipmentItem;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [description, setDescription] = useState('');
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  function submit() {
    const nextProblem = findReportDescriptionProblem(description);
    setProblem(nextProblem);
    if (nextProblem) return;
    setSent(true);
    void action.run({
      path: '/labs/reports',
      method: 'POST',
      body: reportCreateBody(equipment.id, description),
      success: 'Đã gửi phiếu báo hỏng thiết bị.',
      onSuccess: onDone,
    });
  }

  return <FormDialog
    heading="Báo hỏng thiết bị"
    confirmLabel="Gửi phiếu"
    busy={action.busy}
    error={sent ? action.error : ''}
    problem={problem}
    onSubmit={submit}
    onClose={onClose}>
    <p>Thiết bị: <strong>{nameWithCode(equipment.name, equipment.code)}</strong></p>
    <label>Mô tả hỏng hóc (bắt buộc)
      <textarea
        rows={4}
        maxLength={2000}
        autoFocus
        disabled={action.busy}
        aria-invalid={problem ? true : undefined}
        value={description}
        onChange={event => { setDescription(event.target.value); setProblem(''); }} />
    </label>
  </FormDialog>;
}
