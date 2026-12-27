import { useState } from 'react';
import type { FormEvent } from 'react';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { equipmentConditionLabels } from '../../shared/lab-words';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { EquipmentCondition, EquipmentItem } from './labs-api';
import {
  emptyEquipmentDraft,
  equipmentCreateBody,
  equipmentDraftOf,
  equipmentEditBody,
  checkEquipment,
} from './labs-forms';
import type { EquipmentDraft } from './labs-forms';

export function EquipmentForm({ roomId, edited, action, onDone, onCancel }: {
  roomId: string;
  edited?: EquipmentItem;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onCancel: () => void;
}) {
  const [draft, setDraft] = useState<EquipmentDraft>(() => (edited ? equipmentDraftOf(edited) : emptyEquipmentDraft()));
  const { form, problems, check } = useFormProblems(checkEquipment(draft));
  const releaseChanges = useUnsavedForm(draft);
  const [sent, setSent] = useState(false);

  function change(changes: Partial<EquipmentDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;
    setSent(true);
    void action.run({
      path: edited ? `/labs/equipment/${edited.id}` : `/labs/rooms/${roomId}/equipment`,
      method: edited ? 'PUT' : 'POST',
      body: edited ? equipmentEditBody(draft, edited.version) : equipmentCreateBody(draft),
      success: edited ? 'Đã cập nhật thiết bị.' : 'Đã thêm thiết bị.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-form lab-equipment-form" ref={form} noValidate onSubmit={submit}>
    <h3>{edited ? 'Sửa thiết bị' : 'Thêm thiết bị'}</h3>
    <div className="workspace-form-grid">
      <label>Mã thiết bị
        <input
          type="text"
          maxLength={50}
          value={draft.code}
          disabled={action.busy}
          aria-invalid={isWrong(problems.code)}
          onChange={event => change({ code: event.target.value })} />
        <FieldProblem text={problems.code} />
      </label>
      <label>Tên thiết bị
        <input
          type="text"
          maxLength={150}
          value={draft.name}
          disabled={action.busy}
          aria-invalid={isWrong(problems.name)}
          onChange={event => change({ name: event.target.value })} />
        <FieldProblem text={problems.name} />
      </label>
      <label>Số lượng
        <input
          type="number"
          min={1}
          step={1}
          inputMode="numeric"
          value={draft.quantity}
          disabled={action.busy}
          aria-invalid={isWrong(problems.quantity)}
          onChange={event => change({ quantity: event.target.value })} />
        <FieldProblem text={problems.quantity} />
      </label>
      <label>Tình trạng
        <select
          value={draft.condition}
          disabled={action.busy}
          onChange={event => change({ condition: event.target.value as EquipmentCondition })}>
          <option value="WORKING">{equipmentConditionLabels.WORKING}</option>
          <option value="BROKEN">{equipmentConditionLabels.BROKEN}</option>
        </select>
      </label>
    </div>
    {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
        {edited ? 'Lưu thay đổi' : 'Thêm thiết bị'}
      </button>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
    </div>
  </form>;
}
