import { useState } from 'react';
import { nameWithCode } from '../../shared/names';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import type { useAction } from '../../shared/use-action';
import { approveAuditNotice } from './eoffice-api';
import type { RequestDetail } from './eoffice-api';

export type RequestDialogStep = 'submit' | 'withdraw' | 'approve' | 'reject' | 'cancel' | 'confirm-cancel' | 'refuse-cancel';

export function RequestDialogs({ step, detail, isHead = false, action, onDone, onClose }: {
  step: RequestDialogStep;
  detail: RequestDetail;
  isHead?: boolean;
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
      {detail.current?.role === 'DepartmentHead' && detail.current.overdue && !isHead && <p>
        Đơn đã chờ Trưởng Bộ môn quá 48 giờ. Bạn duyệt thay bước này và duyệt luôn bước của Trưởng khoa.
      </p>}
      <p>{approveAuditNotice}</p>
    </ConfirmDialog>;
  }
  if (step === 'cancel') {
    return <ReasonDialog heading="Xin hủy đơn đã duyệt" label="Lý do hủy" confirmLabel="Gửi yêu cầu hủy" danger {...shared}
      onConfirm={reason => send('/cancel', { reason, version }, 'Đã gửi yêu cầu hủy đơn.')}>
      <p>Đơn vẫn có hiệu lực cho đến khi Trưởng khoa xác nhận hủy.</p>
    </ReasonDialog>;
  }
  if (step === 'confirm-cancel') {
    return <ConfirmDialog heading="Xác nhận hủy đơn" confirmLabel="Xác nhận hủy" danger {...shared}
      onConfirm={() => send('/cancel/approve', { version }, 'Đã hủy đơn.')}>
      <p>Đơn <strong>{nameWithCode(detail.title, detail.code)}</strong> không còn hiệu lực.{detail.classChange && ' Buổi học trở về lịch cũ.'}</p>
    </ConfirmDialog>;
  }
  if (step === 'refuse-cancel') {
    return <ReasonDialog heading="Giữ đơn đã duyệt" label="Lý do không hủy" confirmLabel="Giữ đơn" {...shared}
      onConfirm={reason => send('/cancel/reject', { reason, version }, 'Đã giữ đơn, không hủy.')}>
      <p>Người tạo đơn được báo là đơn vẫn có hiệu lực.</p>
    </ReasonDialog>;
  }
  return <ReasonDialog heading="Từ chối đơn" label="Lý do từ chối" confirmLabel="Từ chối" danger {...shared}
    onConfirm={reason => send('/reject', { reason, version }, 'Đã từ chối đơn.')}>
    <p>Người tạo đơn nhận được lý do từ chối này.</p>
  </ReasonDialog>;
}
