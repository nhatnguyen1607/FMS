import { useState } from 'react';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import type { useAction } from '../../shared/use-action';
import type { SyllabusActions, SyllabusVersion } from './curriculum-api';

export type SyllabusStep = Exclude<keyof SyllabusActions, 'edit'>;

export function StepDialog({ step, version, action, onDone, onClose }: {
  step: SyllabusStep; version: SyllabusVersion; action: ReturnType<typeof useAction>; onDone: () => void; onClose: () => void;
}) {
  // A message from before this dialog was opened does not belong to it.
  const [sent, setSent] = useState(false);
  const send = (success: string, reason?: string) => {
    setSent(true);
    void action.run({ path: `/syllabuses/${version.id}/${step}`, method: 'POST', body: { reason, version: version.version }, success, onSuccess: onDone });
  };
  const shared = { busy: action.busy, error: sent ? action.error : '', onClose };

  if (step === 'submit') return <ConfirmDialog heading="Gửi duyệt đề cương" confirmLabel="Gửi duyệt" {...shared} onConfirm={() => send('Đã gửi đề cương để duyệt.')}>
    <p>Trong lúc chờ duyệt, đề cương không sửa được, trừ khi được trả lại.</p>
  </ConfirmDialog>;
  if (step === 'approve') return <ConfirmDialog heading="Duyệt đề cương" confirmLabel="Duyệt" {...shared} onConfirm={() => send('Đã duyệt đề cương.')}>
    <p>{version.status === 'DEAN_REVIEW' ? 'Đây là bước duyệt cuối. Sau khi duyệt, phiên bản này được áp dụng và không sửa được nữa.' : 'Đề cương được chuyển sang bước duyệt tiếp theo.'}</p>
  </ConfirmDialog>;
  return <ReasonDialog heading="Trả lại đề cương" label="Lý do trả lại" confirmLabel="Trả lại" danger {...shared} onConfirm={reason => send('Đã trả lại đề cương.', reason)}>
    <p>{version.writtenBy} nhận được lý do này, sửa đề cương rồi gửi duyệt lại từ bước đầu.</p>
  </ReasonDialog>;
}
