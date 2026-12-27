import { useState } from 'react';
import { FormDialog } from '../../shared/Dialogs';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { nameWithCode } from '../../shared/names';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { EquipmentItem } from './labs-api';
import { checkReportCreate, reportCreateBody } from './labs-forms';

export function ReportCreateDialog({ equipment, action, onDone, onClose }: {
  equipment: EquipmentItem;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [description, setDescription] = useState('');
  const { form, problems, check } = useFormProblems(checkReportCreate(description));
  const releaseChanges = useUnsavedForm(description);
  const [sent, setSent] = useState(false);

  function submit() {
    if (!check()) return;
    setSent(true);
    void action.run({
      path: '/labs/reports',
      method: 'POST',
      body: reportCreateBody(equipment.id, description),
      success: 'Đã gửi phiếu báo hỏng thiết bị.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading="Báo hỏng thiết bị"
    confirmLabel="Gửi phiếu"
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p>Thiết bị: <strong>{nameWithCode(equipment.name, equipment.code)}</strong></p>
    <label>Mô tả hỏng hóc (bắt buộc)
      <textarea
        rows={4}
        maxLength={2000}
        autoFocus
        disabled={action.busy}
        aria-invalid={isWrong(problems.description)}
        value={description}
        onChange={event => setDescription(event.target.value)} />
      <FieldProblem text={problems.description} />
    </label>
  </FormDialog>;
}
