import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { todayText } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { periods } from '../../shared/timetable';
import { confirmLeaving, useUnsavedForm } from '../../shared/unsaved-changes';
import type { useAction } from '../../shared/use-action';
import type { BookingCreateResult, BookingDetail, BookingEditResult, RoomOption } from './labs-api';
import {
  bookingCreateBody,
  bookingDraftOf,
  bookingEditBody,
  emptyBookingDraft,
  checkBooking,
} from './labs-forms';
import type { BookingDraft } from './labs-forms';

export function BookingForm({ mode, edited, initialRoomId, action, onDone, onCancel }: {
  mode: 'create' | 'edit';
  edited?: BookingDetail;
  initialRoomId?: string;
  action: ReturnType<typeof useAction>;
  onDone: (result: { id?: string; warnings: string[] }) => void;
  onCancel: () => void;
}) {
  const today = todayText();
  const roomOptions = useServerData<RoomOption[]>('/labs/rooms/options');
  const [draft, setDraft] = useState<BookingDraft>(() => (
    edited ? bookingDraftOf(edited) : emptyBookingDraft(today, initialRoomId)
  ));
  const [sent, setSent] = useState(false);

  const options = roomOptions.data ?? [];
  const selectedRoom = options.find(room => room.id === draft.roomId) ?? null;
  const capacity = selectedRoom?.capacity ?? (edited && edited.room.id === draft.roomId ? edited.capacity : undefined);
  const optionMissing = Boolean(draft.roomId) && !selectedRoom && edited?.room.id === draft.roomId;

  const { form, problems, check } = useFormProblems(checkBooking(draft, today, capacity));
  const releaseChanges = useUnsavedForm(draft);

  function change(changes: Partial<BookingDraft>) {
    setDraft(old => ({ ...old, ...changes }));
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!check()) return;
    setSent(true);
    if (edited) {
      void action.run<BookingEditResult>({
        path: `/labs/bookings/${edited.id}`,
        method: 'PUT',
        body: bookingEditBody(draft, edited.version),
        success: 'Đã cập nhật lịch đặt phòng.',
        onSuccess: result => {
          releaseChanges();
          onDone({ id: edited.id, warnings: result.warnings });
        },
      });
      return;
    }
    void action.run<BookingCreateResult>({
      path: '/labs/bookings',
      method: 'POST',
      body: bookingCreateBody(draft),
      success: 'Đã gửi lịch đặt phòng chờ duyệt.',
      onSuccess: result => {
        releaseChanges();
        onDone({ id: result.id, warnings: result.warnings });
      },
    });
  }

  function cancel() {
    if (confirmLeaving()) onCancel();
  }

  return <form className="workspace-panel workspace-form lab-form" ref={form} noValidate onSubmit={submit}>
    <h2>{mode === 'edit' ? 'Sửa lịch đặt phòng' : 'Đặt phòng Lab'}</h2>
    <SourceErrors sources={[roomOptions]} />
    {!roomOptions.data && roomOptions.error === '' && <LoadingPanel />}
    {roomOptions.data && options.length === 0 && mode === 'create' ? (
      <>
        <p className="workspace-notice tone-warning">Hiện chưa có phòng Lab đang dùng trong Khoa của bạn.</p>
        <div className="workspace-inline">
          <button className="workspace-button" type="button" onClick={onCancel}>Đóng</button>
        </div>
      </>
    ) : <>
      <div className="workspace-form-grid">
        <label>Phòng Lab
          <select value={draft.roomId} aria-invalid={isWrong(problems.roomId)} disabled={action.busy} onChange={event => change({ roomId: event.target.value })}>
            <option value="">Chọn phòng Lab</option>
            {optionMissing && edited && (
              <option value={edited.room.id}>
                {nameWithCode(edited.room.name, edited.room.code)} · {formatNumber(edited.capacity)} chỗ
              </option>
            )}
            {options.map(room => (
              <option value={room.id} key={room.id}>
                {nameWithCode(room.name, room.code)} · {formatNumber(room.capacity)} chỗ
              </option>
            ))}
          </select>
          <FieldProblem text={problems.roomId} />
          {capacity !== undefined && <span className="workspace-hint">Sức chứa: {formatNumber(capacity)} chỗ</span>}
        </label>
        <label>Ngày sử dụng
          <DateInput
            min={today}
            value={draft.usedOn}
            disabled={action.busy}
            problem={problems.usedOn}
            onChange={day => change({ usedOn: day })} />
        </label>
        <label>Tiết bắt đầu
          <select value={draft.firstPeriod} aria-invalid={isWrong(problems.firstPeriod)} disabled={action.busy} onChange={event => change({ firstPeriod: event.target.value })}>
            <option value="">Chọn tiết</option>
            {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
          </select>
          <FieldProblem text={problems.firstPeriod} />
        </label>
        <label>Tiết kết thúc
          <select value={draft.lastPeriod} aria-invalid={isWrong(problems.lastPeriod)} disabled={action.busy} onChange={event => change({ lastPeriod: event.target.value })}>
            <option value="">Chọn tiết</option>
            {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
          </select>
          <FieldProblem text={problems.lastPeriod} />
        </label>
        <label>Số người sử dụng
          <input
            type="number"
            min={1}
            max={capacity}
            step={1}
            inputMode="numeric"
            value={draft.peopleCount}
            disabled={action.busy}
            aria-invalid={isWrong(problems.peopleCount)}
            onChange={event => change({ peopleCount: event.target.value })} />
          <FieldProblem text={problems.peopleCount} />
        </label>
      </div>
      <label>Mục đích sử dụng
        <textarea
          rows={3}
          maxLength={500}
          value={draft.purpose}
          disabled={action.busy}
          aria-invalid={isWrong(problems.purpose)}
          onChange={event => change({ purpose: event.target.value })} />
        <FieldProblem text={problems.purpose} />
      </label>
      {sent && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
      <div className="workspace-inline">
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
          {mode === 'edit' ? 'Lưu thay đổi' : 'Đặt phòng'}
        </button>
        <button className="workspace-button" type="button" disabled={action.busy} onClick={cancel}>Hủy</button>
      </div>
    </>}
  </form>;
}
