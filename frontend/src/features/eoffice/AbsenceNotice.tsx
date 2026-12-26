import { nameWithCode } from '../../shared/names';
import { requestKindLabels } from '../../shared/request-words';
import { formatDay } from '../../shared/semesters';
import { describePeriods, weekdayName, weekdayOf } from '../../shared/timetable';
import { requestStatuses } from './eoffice-api';
import type { Absence } from './eoffice-api';

/** Warns about the days of a leave or travel request. The author may still send it and the approver may still approve it. */
export function AbsenceNotice({ absence: { startsInPast, others, classes, classCount }, own = false }: { absence: Absence; own?: boolean }) {
  if (!startsInPast && others.length === 0 && classCount === 0) return null;
  const person = own ? 'Bạn' : 'Người tạo đơn';
  return <div className="request-notes" role="note">
    {startsInPast && <p>Đơn xin cho ngày đã qua tính đến lúc gửi.</p>}
    {others.length > 0 && <>
      <strong>{person} đã có đơn khác trong những ngày này</strong>
      <ul>{others.map(other => <li key={other.id}>
        {requestKindLabels[other.kind]} {other.code}, {formatDay(other.startsOn)} – {formatDay(other.endsOn)}, {requestStatuses[other.status].label.toLocaleLowerCase('vi-VN')}
      </li>)}</ul>
    </>}
    {classCount > 0 && <>
      <strong>{person} có {classCount} buổi dạy trong những ngày này</strong>
      <ul>{classes.map(item => <li key={`${item.classCode}:${item.day}:${item.firstPeriod}`}>
        {weekdayName(weekdayOf(item.day))}, {formatDay(item.day)}, {describePeriods(item)}: {nameWithCode(item.courseName, item.classCode)}, phòng {item.room}
      </li>)}</ul>
      {classCount > classes.length && <p>Còn {classCount - classes.length} buổi khác.</p>}
      <p>{own ? 'Hãy tạo đơn đổi lịch giảng hoặc nhờ người dạy thay cho các buổi này.' : 'Hãy kiểm tra việc dạy bù hoặc dạy thay trước khi duyệt.'}</p>
    </>}
  </div>;
}
