import { useState } from 'react';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { formatStatusDetails } from './advising-api';
import type { EntriesPage, StudentDetail } from './advising-api';
import { studentEntriesPath } from './advising-query';
import { ClassLink, EntryLink, StudyStatusBadge, WarningLevelBadge } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';
import { EntryForm } from './EntryForm';

const entryNoun = 'buổi tư vấn';

export function StudentScreen({ studentId, onOpen }: {
  studentId: string;
  onOpen: OpenAdvisingView;
}) {
  const [entryPage, setEntryPage] = useState(1);
  const [writing, setWriting] = useState(false);

  const detail = useServerData<StudentDetail>(`/advising/students/${studentId}`);
  const entries = useServerData<EntriesPage>(studentEntriesPath(studentId, entryPage));
  const action = useAction();

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const student = detail.data;
  const hasLeft = student.status.code !== 'STUDYING';
  const statusDetails = formatStatusDetails(student.status);
  const canWrite = student.actions.canCounsel && student.class !== null;
  const busy = action.busy || detail.loading || detail.error !== '';
  const visibleAction = writing ? { notice: action.notice, error: '' } : action;

  function finishWriting() {
    setWriting(false);
    setEntryPage(1);
    entries.reload();
  }

  return <>
    <ScreenMessages action={visibleAction} sources={[detail, entries]} />
    <article className="workspace-panel advising-card" aria-label="Thông tin sinh viên">
      <div className="advising-head">
        <div className="record-head-title">
          <h2>{nameWithCode(student.name, student.code)}</h2>
        </div>
        <dl className="record-facts">
          <div><dt>Mã sinh viên</dt><dd className="workspace-tabular">{student.code}</dd></div>
          <div>
            <dt>Lớp</dt>
            <dd>
              {student.class
                ? <ClassLink id={student.class.id} onOpen={onOpen}>{`Lớp ${student.class.code}`}</ClassLink>
                : <span className="workspace-muted">Chưa xếp lớp</span>}
            </dd>
          </div>
          <div><dt>Cố vấn hiện tại</dt><dd>{student.adviser?.name ?? <span className="workspace-muted">Chưa có</span>}</dd></div>
          <div>
            <dt>Tình trạng</dt>
            <dd>
              <StudyStatusBadge status={student.status.code} />
              {statusDetails && <span className="advising-subtext workspace-tabular">{statusDetails}</span>}
            </dd>
          </div>
        </dl>
      </div>
    </article>

    {hasLeft && (
      <p className="advising-quiet-note">
        Sinh viên này không còn thuộc phạm vi cố vấn học tập. Các ghi nhận tư vấn trước đó vẫn được giữ lại.
      </p>
    )}

    {canWrite && !writing && (
      <div className="record-steps" role="group" aria-label="Thao tác tư vấn sinh viên">
        <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setWriting(true)}>
          <Icon name="people" size={18} />Ghi tư vấn
        </button>
      </div>
    )}

    {writing && student.class && (
      <EntryForm
        mode="create"
        fixedClass={student.class}
        fixedKind="COUNSELLING"
        fixedStudent={{ id: student.id, code: student.code, name: student.name }}
        action={action}
        onDone={finishWriting}
        onCancel={() => setWriting(false)} />
    )}

    {student.semesters.length > 0 ? student.semesters.map(semester => (
      <section className="workspace-panel" key={semester.semester.id} aria-label={semesterName(semester.semester.code)}>
        <div className="workspace-panel-header">
          <h2>{semesterName(semester.semester.code)}</h2>
          <div className="advising-semester-summary">
            <span>Điểm trung bình: <strong className="workspace-tabular">{semester.averageScore === null ? 'Chưa có' : formatNumber(semester.averageScore)}</strong></span>
            <span>Tín chỉ đạt: <strong className="workspace-tabular">{semester.earnedCredits === null ? 'Chưa có' : formatNumber(semester.earnedCredits)}</strong></span>
            <WarningLevelBadge level={semester.warningLevel} />
          </div>
        </div>
        {semester.results.length > 0 ? (
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label={`Bảng điểm ${semesterName(semester.semester.code)}`}>
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Học phần</th>
                <th scope="col">Lớp học phần</th>
                <th scope="col" className="workspace-num">Tín chỉ</th>
                <th scope="col" className="workspace-num">Điểm</th>
                <th scope="col">Kết quả</th>
              </tr></thead>
              <tbody>{semester.results.map(item => (
                <tr key={`${item.course.code}:${item.classCode}`}>
                  <th scope="row">{nameWithCode(item.course.name, item.course.code)}</th>
                  <td data-label="Lớp học phần" className="workspace-tabular">{item.classCode}</td>
                  <td data-label="Tín chỉ" className="workspace-num">{formatNumber(item.course.credits)}</td>
                  <td data-label="Điểm" className="workspace-num">{formatNumber(item.score)}</td>
                  <td data-label="Kết quả">
                    <StatusBadge tone={item.passed ? 'success' : 'danger'}>{item.passed ? 'Đạt' : 'Trượt'}</StatusBadge>
                  </td>
                </tr>
              ))}</tbody>
            </table>
          </div>
        ) : <p className="workspace-empty">Chưa có điểm học phần trong học kỳ này.</p>}
      </section>
    )) : (
      <section className="workspace-panel" aria-label="Kết quả các học kỳ">
        <p className="workspace-empty">Sinh viên chưa có dữ liệu kết quả học tập.</p>
      </section>
    )}

    <section className="workspace-panel" aria-label="Nhật ký tư vấn học tập" aria-busy={entries.loading}>
      <div className="workspace-panel-header">
        <h2>Nhật ký tư vấn học tập {entries.data && <span className="workspace-count">{formatNumber(entries.data.total)}</span>}</h2>
      </div>
      {entries.data ? (
        entries.data.items.length > 0 ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng nhật ký tư vấn sinh viên">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Ngày</th>
                <th scope="col">Lớp</th>
                <th scope="col">Nội dung</th>
                <th scope="col">Người ghi</th>
              </tr></thead>
              <tbody>{entries.data.items.map(entry => (
                <tr key={entry.id}>
                  <td data-label="Ngày" className="workspace-tabular">{formatDay(entry.heldOn)}</td>
                  <td data-label="Lớp">Lớp {entry.class.code}</td>
                  <td data-label="Nội dung">
                    <EntryLink id={entry.id} onOpen={onOpen}>{entry.updatedAt ? 'Xem ghi nhận (Đã sửa)' : 'Xem ghi nhận'}</EntryLink>
                    <span className="advising-snippet">{entry.content}</span>
                  </td>
                  <td data-label="Người ghi">{entry.writtenBy.name}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
          <Pager data={entries.data} page={entryPage} noun={entryNoun} onPageChange={setEntryPage} />
        </> : <p className="workspace-empty">Sinh viên chưa có ghi nhận tư vấn học tập nào.</p>
      ) : entries.error === '' && <LoadingPanel />}
    </section>
  </>;
}
