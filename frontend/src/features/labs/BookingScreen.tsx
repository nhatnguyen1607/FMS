import { useState } from 'react';
import { DecisionBar } from '../../shared/DecisionBar';
import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { describePeriods } from '../../shared/timetable';
import { useAction } from '../../shared/use-action';
import { BookingDialogs } from './BookingDialogs';
import type { BookingDialogStep } from './BookingDialogs';
import { BookingForm } from './BookingForm';
import type { BookingDetail } from './labs-api';
import { BookingStatusBadge, BookingWarnings, RoomLink } from './LabsParts';
import type { OpenView } from './LabsParts';

export function BookingScreen({ bookingId, onOpen }: { bookingId: string; onOpen: OpenView }) {
  const detail = useServerData<BookingDetail>(`/labs/bookings/${bookingId}`);
  const action = useAction();
  const [step, setStep] = useState<BookingDialogStep | null>(null);
  const [editing, setEditing] = useState(false);

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const data = detail.data;
  const busy = action.busy || detail.loading || detail.error !== '';

  function finishEditing() {
    setEditing(false);
    detail.reload();
  }

  function finishDialog() {
    setStep(null);
    detail.reload();
  }

  if (editing) {
    return <>
      <ScreenMessages action={{ notice: action.notice, error: '' }} sources={[detail]} />
      <BookingForm
        key={data.version}
        mode="edit"
        edited={data}
        action={action}
        onDone={finishEditing}
        onCancel={() => { setEditing(false); if (action.error) detail.reload(); }} />
    </>;
  }

  const { actions } = data;
  const hasSecondaryActions = actions.canEdit || actions.canCancel;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel record-card" aria-label="Chi tiết lịch đặt phòng">
      <div className="record-card-head">
        <div className="record-head-title">
          <h2>{nameWithCode(data.room.name, data.room.code)}</h2>
          <BookingStatusBadge status={data.status} />
          {data.mayDecide && <StatusBadge tone="warning">Chờ bạn duyệt</StatusBadge>}
        </div>
        <dl className="record-facts">
          <div><dt>Phòng Lab</dt><dd><RoomLink id={data.room.id} onOpen={onOpen}>{nameWithCode(data.room.name, data.room.code)}</RoomLink></dd></div>
          <div><dt>Ngày sử dụng</dt><dd className="workspace-tabular">{formatDay(data.usedOn)}</dd></div>
          <div><dt>Tiết học</dt><dd className="workspace-tabular">{describePeriods(data)}</dd></div>
          <div><dt>Số người</dt><dd className="workspace-tabular">{formatNumber(data.peopleCount)} / {formatNumber(data.capacity)} chỗ</dd></div>
          <div><dt>Người đặt</dt><dd>{data.bookedBy.name}</dd></div>
          <div><dt>Khoa</dt><dd>{data.faculty.name}</dd></div>
          <div><dt>Bộ môn</dt><dd>{data.department?.name ?? <span className="workspace-muted">—</span>}</dd></div>
          <div><dt>Thời gian đặt</dt><dd className="workspace-tabular">{formatTime(data.createdAt)}</dd></div>
        </dl>
      </div>

      {data.warnings.length > 0 && (
        <section className="record-section" aria-label="Cảnh báo trùng lịch">
          <BookingWarnings warnings={data.warnings} />
        </section>
      )}

      <div className="record-body">
        <section className="record-section" aria-label="Mục đích sử dụng">
          <h3>Mục đích sử dụng</h3>
          <p className="lab-text">{data.purpose}</p>
        </section>

        <section className="record-section" aria-label="Kết quả duyệt">
          <h3>Kết quả duyệt</h3>
          {data.reviewedAt ? <dl className="lab-review-facts">
            <div><dt>Người duyệt</dt><dd>{data.reviewedBy ?? '—'}</dd></div>
            <div><dt>Thời gian duyệt</dt><dd className="workspace-tabular">{formatTime(data.reviewedAt)}</dd></div>
            {data.reviewNote && <div><dt>Lý do từ chối</dt><dd className="lab-text">{data.reviewNote}</dd></div>}
          </dl> : <p className="workspace-muted">Chưa có quyết định duyệt.</p>}
        </section>
      </div>
    </article>

    {hasSecondaryActions && <div className="record-steps" role="group" aria-label="Thao tác lịch đặt phòng">
      {actions.canEdit && <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa</button>}
      {actions.canCancel && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('cancel')}>Hủy lịch</button>}
    </div>}

    {actions.canDecide && (
      <DecisionBar label="Duyệt lịch đặt phòng" busy={busy} onReject={() => setStep('reject')} onApprove={() => setStep('approve')} />
    )}

    {step && <BookingDialogs
      key={step}
      step={step}
      detail={data}
      action={action}
      onDone={finishDialog}
      onClose={() => { setStep(null); if (action.error) detail.reload(); }} />}
  </>;
}
