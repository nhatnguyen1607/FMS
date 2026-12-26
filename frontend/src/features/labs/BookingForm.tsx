import { useState } from 'react';
import type { FormEvent } from 'react';
import { DateInput } from '../../shared/DateInput';
import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { todayText } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { periods } from '../../shared/timetable';
import type { useAction } from '../../shared/use-action';
import type { BookingCreateResult, BookingDetail, BookingEditResult, RoomOption } from './labs-api';
import {
  bookingCreateBody,
  bookingDraftOf,
  bookingEditBody,
  emptyBookingDraft,
  findBookingProblem,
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
  const [problem, setProblem] = useState('');
  const [sent, setSent] = useState(false);

  const options = roomOptions.data ?? [];
  const selectedRoom = options.find(room => room.id === draft.roomId) ?? null;
  const capacity = selectedRoom?.capacity ?? (edited && edited.room.id === draft.roomId ? edited.capacity : undefined);
  const optionMissing = Boolean(draft.roomId) && !selectedRoom && edited?.room.id === draft.roomId;

  function change(changes: Partial<BookingDraft>) {
    setDraft(old => ({ ...old, ...changes }));
    setProblem('');
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const nextProblem = findBookingProblem(draft, today, capacity);
    setProblem(nextProblem);
    if (nextProblem) return;
    setSent(true);
    if (edited) {
      void action.run<BookingEditResult>({
        path: `/labs/bookings/${edited.id}`,
        method: 'PUT',
        body: bookingEditBody(draft, edited.version),
        success: 'Đã cập nhật lịch đặt phòng.',
        onSuccess: result => onDone({ id: edited.id, warnings: result.warnings }),
      });
      return;
    }
    void action.run<BookingCreateResult>({
      path: '/labs/bookings',
      method: 'POST',
      body: bookingCreateBody(draft),
      success: 'Đã gửi lịch đặt phòng chờ duyệt.',
      onSuccess: result => onDone({ id: result.id, warnings: result.warnings }),
    });
  }

  return <form className="workspace-panel workspace-form lab-form" noValidate onSubmit={submit}>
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
          <select value={draft.roomId} disabled={action.busy} onChange={event => change({ roomId: event.target.value })}>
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
          {capacity !== undefined && <span className="workspace-hint">Sức chứa: {formatNumber(capacity)} chỗ</span>}
        </label>
        <label>Ngày sử dụng
          <DateInput
            min={today}
            value={draft.usedOn}
            disabled={action.busy}
            onChange={day => change({ usedOn: day })} />
        </label>
        <label>Tiết bắt đầu
          <select value={draft.firstPeriod} disabled={action.busy} onChange={event => change({ firstPeriod: event.target.value })}>
            <option value="">Chọn tiết</option>
            {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
          </select>
        </label>
        <label>Tiết kết thúc
          <select value={draft.lastPeriod} disabled={action.busy} onChange={event => change({ lastPeriod: event.target.value })}>
            <option value="">Chọn tiết</option>
            {periods.map(period => <option value={period} key={period}>Tiết {period}</option>)}
          </select>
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
            onChange={event => change({ peopleCount: event.target.value })} />
        </label>
      </div>
      <label>Mục đích sử dụng
        <textarea
          rows={3}
          maxLength={500}
          value={draft.purpose}
          disabled={action.busy}
          onChange={event => change({ purpose: event.target.value })} />
      </label>
      {problem && <p className="workspace-field-error" role="alert">{problem}</p>}
      {sent && !problem && action.error && <p className="workspace-notice tone-danger" role="alert">{action.error}</p>}
      <div className="workspace-inline">
        <button className="workspace-button workspace-primary" type="submit" disabled={action.busy}>
          {mode === 'edit' ? 'Lưu thay đổi' : 'Đặt phòng'}
        </button>
        <button className="workspace-button" type="button" disabled={action.busy} onClick={onCancel}>Hủy</button>
      </div>
    </>}
  </form>;
}
