import { useState } from 'react';
import { nameWithCode } from '../../shared/names';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import type { useAction } from '../../shared/use-action';
import { approveAuditNotice } from './eoffice-api';
import type { RequestDetail } from './eoffice-api';

export type RequestDialogStep = 'submit' | 'withdraw' | 'approve' | 'reject';

export function RequestDialogs({ step, detail, action, onDone, onClose }: {
  step: RequestDialogStep;
  detail: RequestDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [sent, setSent] = useState(false);
  const { version } = detail;
  const shared = { busy: action.busy, error: sent ? action.error : '', onClose };

  function send(path: string, body: unknown, success: string) {
    setSent(true);
    void action.run({ path: `/requests/${detail.id}${path}`, method: 'POST', body, success, onSuccess: onDone });
  }

  if (step === 'submit') {
    return <ConfirmDialog heading="Gửi duyệt đơn" confirmLabel="Gửi duyệt" {...shared}
      onConfirm={() => send('/submit', { version }, 'Đã gửi đơn để duyệt.')}>
      <p>Gửi đơn <strong>{nameWithCode(detail.title, detail.code)}</strong> để bắt đầu quy trình duyệt.</p>
    </ConfirmDialog>;
  }
  if (step === 'withdraw') {
    return <ConfirmDialog heading="Rút đơn" confirmLabel="Rút đơn" danger {...shared}
      onConfirm={() => send('/withdraw', { version }, 'Đã rút đơn.')}>
      <p>Đơn <strong>{nameWithCode(detail.title, detail.code)}</strong> sẽ chuyển sang trạng thái đã rút và không thể sửa hoặc gửi lại.</p>
    </ConfirmDialog>;
  }
  if (step === 'approve') {
    return <ConfirmDialog heading="Duyệt đơn" confirmLabel="Duyệt" {...shared}
      onConfirm={() => send('/approve', { version }, 'Đã duyệt đơn.')}>
      <p>{approveAuditNotice}</p>
    </ConfirmDialog>;
  }
  return <ReasonDialog heading="Từ chối đơn" label="Lý do từ chối" confirmLabel="Từ chối" danger {...shared}
    onConfirm={reason => send('/reject', { reason, version }, 'Đã từ chối đơn.')}>
    <p>Người tạo đơn nhận được lý do từ chối này.</p>
  </ReasonDialog>;
}
