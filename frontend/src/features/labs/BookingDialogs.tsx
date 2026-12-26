import { useState } from 'react';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import { nameWithCode } from '../../shared/names';
import { formatDay } from '../../shared/semesters';
import { describePeriods } from '../../shared/timetable';
import type { useAction } from '../../shared/use-action';
import type { BookingDetail } from './labs-api';

export type BookingDialogStep = 'cancel' | 'approve' | 'reject';

export function BookingDialogs({ step, detail, action, onDone, onClose }: {
  step: BookingDialogStep;
  detail: BookingDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [sent, setSent] = useState(false);
  const { version } = detail;
  const shared = { busy: action.busy, error: sent ? action.error : '', onClose };
  const label = `${nameWithCode(detail.room.name, detail.room.code)}, ${formatDay(detail.usedOn)}, ${describePeriods(detail)}`;

  function send(path: string, body: unknown, success: string) {
    setSent(true);
    void action.run({ path: `/labs/bookings/${detail.id}${path}`, method: 'POST', body, success, onSuccess: onDone });
  }

  if (step === 'cancel') {
    return <ConfirmDialog heading="Hủy lịch đặt phòng" confirmLabel="Hủy lịch" danger {...shared}
      onConfirm={() => send('/cancel', { version }, 'Đã hủy lịch đặt phòng.')}>
      <p>Hủy lịch đặt <strong>{label}</strong>? Thông tin lịch đặt vẫn được lưu lại.</p>
    </ConfirmDialog>;
  }
  if (step === 'approve') {
    return <ConfirmDialog heading="Duyệt lịch đặt phòng" confirmLabel="Duyệt" {...shared}
      onConfirm={() => send('/approve', { version }, 'Đã duyệt lịch đặt phòng.')}>
      <p>Duyệt lịch đặt <strong>{label}</strong> cho <strong>{detail.bookedBy.name}</strong>?</p>
    </ConfirmDialog>;
  }
  return <ReasonDialog heading="Từ chối lịch đặt phòng" label="Lý do từ chối" confirmLabel="Từ chối" danger {...shared}
    onConfirm={reason => send('/reject', { reason, version }, 'Đã từ chối lịch đặt phòng.')}>
    <p>Người đặt phòng sẽ nhận được lý do từ chối này.</p>
  </ReasonDialog>;
}
