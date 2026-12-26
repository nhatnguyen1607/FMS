import { fileAddress } from '../../shared/api';
import { formatMoney } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { requestKindLabels } from '../../shared/request-words';
import { formatDay, formatTime, semesterName } from '../../shared/semesters';
import { describePeriods, weekdayName, weekdayOf } from '../../shared/timetable';
import { timetableNotice } from './eoffice-api';
import type { ClassChangeDetail, ClassCheck, RequestDetail } from './eoffice-api';

export function RequestFacts({ request }: { request: RequestDetail }) {
  return <dl className="record-facts">
    <div><dt>Mã đơn</dt><dd className="workspace-tabular">{request.code}</dd></div>
    <div><dt>Loại đơn</dt><dd>{requestKindLabels[request.kind]}</dd></div>
    <div><dt>Người tạo</dt><dd>{request.author.name}</dd></div>
    <div><dt>Khoa</dt><dd>{request.faculty.name}</dd></div>
    <div><dt>Bộ môn</dt><dd>{request.department?.name ?? <span className="workspace-muted">—</span>}</dd></div>
    <div><dt>Ngày tạo</dt><dd className="workspace-tabular">{formatTime(request.createdAt)}</dd></div>
    {(request.startsOn && request.endsOn) && (
      <div><dt>Thời gian</dt><dd className="workspace-tabular">{formatDay(request.startsOn)} – {formatDay(request.endsOn)}</dd></div>
    )}
    {request.amount !== null && (
      <div><dt>Số tiền đề nghị</dt><dd className="workspace-tabular">{formatMoney(request.amount)}</dd></div>
    )}
    {request.student && (
      <div><dt>Sinh viên</dt><dd>{request.student.name} <span className="workspace-muted workspace-tabular">({request.student.code})</span></dd></div>
    )}
    <div>
      <dt>Tệp đính kèm</dt>
      <dd>
        {request.fileName
          ? <a className="file-link" href={fileAddress(`/requests/${request.id}/file`)}><Icon name="document" size={17} />{request.fileName}</a>
          : <span className="workspace-muted">Không có</span>}
      </dd>
    </div>
  </dl>;
}

/** Shown while the faculty decides about the cancellation, and after the request is cancelled. */
export function CancelReason({ request }: { request: RequestDetail }) {
  if (!request.cancelReason || !request.cancelRequestedAt) return null;
  return <div className="request-notes" role="note">
    <strong>{request.status === 'CANCELLED' ? 'Đơn đã hủy' : 'Người tạo xin hủy đơn, chờ Trưởng khoa xác nhận'}</strong>
    <p>Lý do: {request.cancelReason} <span className="workspace-muted workspace-tabular">({formatTime(request.cancelRequestedAt)})</span></p>
  </div>;
}

function describeDate(day: string): string {
  return `${weekdayName(weekdayOf(day))}, ${formatDay(day)}`;
}

export function ClassChangeSection({ change, check }: { change: ClassChangeDetail; check: ClassCheck | null }) {
  const oldLabel = `${describeDate(change.oldDate)}, ${describePeriods({ firstPeriod: change.oldFirstPeriod, lastPeriod: change.oldLastPeriod })}`;
  const newLabel = `${describeDate(change.newDate)}, ${describePeriods({ firstPeriod: change.newFirstPeriod, lastPeriod: change.newLastPeriod })}, phòng ${change.newRoom}`;

  return <section className="record-section" aria-label="Chi tiết đổi lịch giảng">
    <h3>Chi tiết đổi lịch giảng</h3>
    <dl className="record-facts class-change-facts">
      <div><dt>Học kỳ</dt><dd>{semesterName(change.semesterCode)}</dd></div>
      <div><dt>Lớp học phần</dt><dd>{nameWithCode(check?.courseName, change.classCode)}</dd></div>
      <div><dt>Lịch cũ</dt><dd className="workspace-tabular">{oldLabel}</dd></div>
      <div><dt>Lịch mới</dt><dd className="workspace-tabular">{newLabel}</dd></div>
    </dl>
    {check && check.certain.length > 0 && <ClassClashes title="Trùng lịch, chưa duyệt được" tone="is-certain" lines={check.certain} />}
    {check && check.waiting.length > 0 && <ClassClashes title="Có thể trùng với đơn khác" tone="is-waiting" lines={check.waiting} />}
    <p className="workspace-hint">{timetableNotice}</p>
  </section>;
}

function ClassClashes({ title, tone, lines }: { title: string; tone: 'is-certain' | 'is-waiting'; lines: readonly string[] }) {
  return <div className={`class-clashes ${tone}`} role="note">
    <strong>{title}</strong>
    <ul>{lines.map(line => <li key={line}>{line}</li>)}</ul>
  </div>;
}
