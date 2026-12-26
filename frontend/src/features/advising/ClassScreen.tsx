import { useState } from 'react';
import type { AdvisingEntryKind } from './advising-words';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { formatDay, semesterName, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { canSeeWarnings } from './advising-access';
import { formatAdviserPeriod, formatCounselled, formatSummaryValue } from './advising-api';
import type { EntriesPage, StudentClassDetail, StudentResultsPage } from './advising-api';
import { classDetailPath, classEntriesPath, classStudentsResultsPath } from './advising-query';
import { ClassWarningsValue, EntryKindBadge, EntryLink, StudentLink, WarningLevelBadge } from './AdvisingParts';
import type { OpenAdvisingView } from './AdvisingParts';
import { EntryForm } from './EntryForm';

const studentNoun = 'sinh viên';
const entryNoun = 'ghi nhận';

export function ClassScreen({ active, classId, initialSemesterId, onOpen }: {
  active: Assignment;
  classId: string;
  initialSemesterId: string;
  onOpen: OpenAdvisingView;
}) {
  const [semesterId, setSemesterId] = useState(initialSemesterId);
  const [studentPage, setStudentPage] = useState(1);
  const [entryPage, setEntryPage] = useState(1);
  const [writingKind, setWritingKind] = useState<AdvisingEntryKind | null>(null);

  const semesters = useServerData<Semester[]>('/semesters');
  const detail = useServerData<StudentClassDetail>(classDetailPath(classId, semesterId));
  const effectiveSemesterId = semesterId || detail.data?.semester?.id || '';
  const maySeeResults = detail.data?.actions.canSeeResults ?? false;
  const students = useServerData<StudentResultsPage>(
    maySeeResults ? classStudentsResultsPath(classId, semesterId, studentPage) : null,
  );
  const entries = useServerData<EntriesPage>(classEntriesPath(classId, entryPage));
  const action = useAction();

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[semesters, detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const data = detail.data;
  const maySeeWarnings = canSeeWarnings(active);
  const today = todayText();
  const busy = action.busy || detail.loading || detail.error !== '';
  const visibleAction = writingKind ? { notice: action.notice, error: '' } : action;

  function finishWriting() {
    setWritingKind(null);
    setEntryPage(1);
    detail.reload();
    entries.reload();
    if (maySeeResults) students.reload();
  }

  return <>
    <ScreenMessages action={visibleAction} sources={[semesters, detail, students, entries]} />
    <article className="workspace-panel advising-card" aria-label="Thông tin lớp sinh viên">
      <div className="advising-head">
        <div className="record-head-title">
          <h2>Lớp {data.code}</h2>
          {data.adviser === null && <StatusBadge tone="warning">Chưa có cố vấn</StatusBadge>}
        </div>
        <dl className="record-facts">
          <div><dt>Khóa học</dt><dd className="workspace-tabular">Khóa {data.cohort}</dd></div>
          <div><dt>Khoa</dt><dd>{data.faculty.name}</dd></div>
          <div>
            <dt>Cố vấn hiện tại</dt>
            <dd>
              {data.adviser ? (
                <>
                  {data.adviser.name}
                  {data.adviser.department && <span className="advising-subtext">{data.adviser.department}</span>}
                </>
              ) : <span className="workspace-muted">Chưa có</span>}
            </dd>
          </div>
          <div><dt>Sĩ số</dt><dd className="workspace-tabular">{formatNumber(data.studentCount)}</dd></div>
          <div><dt>Học kỳ đang xem</dt><dd>{data.semester ? semesterName(data.semester.code) : <span className="workspace-muted">Chưa có</span>}</dd></div>
          <div><dt>Buổi họp lớp</dt><dd className="workspace-tabular">{formatNumber(data.meetings)}</dd></div>
          <div><dt>Đã tư vấn</dt><dd className="workspace-tabular">{formatCounselled(data.counselled, data.studentCount)}</dd></div>
          {maySeeWarnings && (
            <div>
              <dt>Sinh viên bị cảnh báo</dt>
              <dd>
                <ClassWarningsValue warnings={data.warnings} warningsMissing={data.warningsMissing} />
                {data.warnings && (
                  <span className="advising-subtext">{semesterName(data.warnings.semester.code)}</span>
                )}
              </dd>
            </div>
          )}
        </dl>
      </div>
      {(semesters.data?.length ?? 0) > 0 && (
        <div className="advising-section">
          <div className="workspace-toolbar" role="group" aria-label="Chọn học kỳ xem lớp">
            <div className="workspace-filters">
              <SemesterFilter
                semesters={semesters.data ?? []}
                value={effectiveSemesterId}
                disabled={writingKind !== null}
                onChange={next => { setSemesterId(next); setStudentPage(1); }} />
            </div>
          </div>
        </div>
      )}
    </article>

    {data.actions.canWrite && writingKind === null && (
      <div className="record-steps" role="group" aria-label="Ghi nhận sổ tay của lớp">
        <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setWritingKind('CLASS_MEETING')}>
          <Icon name="document" size={18} />Ghi họp lớp
        </button>
        <button className="workspace-button" type="button" disabled={busy} onClick={() => setWritingKind('COUNSELLING')}>
          <Icon name="people" size={18} />Ghi tư vấn
        </button>
      </div>
    )}

    {writingKind && (
      <EntryForm
        key={writingKind}
        mode="create"
        fixedClass={{ id: data.id, code: data.code }}
        fixedKind={writingKind}
        action={action}
        onDone={finishWriting}
        onCancel={() => setWritingKind(null)} />
    )}

    <section className="workspace-panel" aria-label="Cố vấn học tập theo thời gian">
      <div className="workspace-panel-header"><h2>Cố vấn học tập</h2></div>
      {data.advisers.length > 0 ? (
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng cố vấn học tập">
          <table className="workspace-table workspace-stack-table advising-table">
            <thead><tr>
              <th scope="col">Cố vấn</th>
              <th scope="col">Thời gian phụ trách</th>
            </tr></thead>
            <tbody>{data.advisers.map(adviser => (
              <tr key={`${adviser.id}:${adviser.startsOn}`}>
                <th scope="row">{adviser.name}</th>
                <td data-label="Thời gian phụ trách" className="workspace-tabular">
                  {formatAdviserPeriod(adviser.startsOn, adviser.endsOn, today)}
                </td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      ) : <p className="workspace-empty">Lớp này chưa có cố vấn học tập.</p>}
    </section>

    {data.actions.canSeeResults && (
      <section className="workspace-panel" aria-label="Sinh viên và kết quả học tập" aria-busy={students.loading}>
        <div className="workspace-panel-header">
          <h2>Sinh viên và kết quả học tập {students.data && <span className="workspace-count">{formatNumber(students.data.total)}</span>}</h2>
          {students.data?.semester && <p className="workspace-muted">Kết quả của {semesterName(students.data.semester.code)}</p>}
        </div>
        {students.data ? (
          students.data.items.length > 0 ? <>
            <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng kết quả sinh viên trong lớp">
              <table className="workspace-table workspace-stack-table advising-table">
                <thead><tr>
                  <th scope="col">Sinh viên</th>
                  <th scope="col" className="workspace-num">Điểm trung bình</th>
                  <th scope="col" className="workspace-num">Tín chỉ đạt</th>
                  <th scope="col">Cảnh báo</th>
                  <th scope="col" className="workspace-num">Học phần trượt</th>
                  <th scope="col">Tư vấn gần nhất</th>
                </tr></thead>
                <tbody>{students.data.items.map(student => (
                  <tr key={student.id}>
                    <th scope="row">
                      <StudentLink id={student.id} onOpen={onOpen}>{nameWithCode(student.name, student.code)}</StudentLink>
                    </th>
                    <td data-label="Điểm trung bình" className="workspace-num">
                      {student.averageScore === null ? <span className="workspace-muted">Chưa có</span> : formatNumber(student.averageScore)}
                    </td>
                    <td data-label="Tín chỉ đạt" className="workspace-num">
                      {student.earnedCredits === null ? <span className="workspace-muted">Chưa có</span> : formatNumber(student.earnedCredits)}
                    </td>
                    <td data-label="Cảnh báo"><WarningLevelBadge level={student.warningLevel} /></td>
                    <td data-label="Học phần trượt" className="workspace-num">{formatSummaryValue(student.failedCourses)}</td>
                    <td data-label="Tư vấn gần nhất" className="workspace-tabular">
                      {student.lastCounselledOn ? formatDay(student.lastCounselledOn) : <span className="workspace-muted">Chưa có</span>}
                    </td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
            <Pager data={students.data} page={studentPage} noun={studentNoun} onPageChange={setStudentPage} />
          </> : <p className="workspace-empty">Chưa có dữ liệu kết quả học tập của sinh viên trong học kỳ này.</p>
        ) : students.error === '' && <LoadingPanel />}
      </section>
    )}

    <section className="workspace-panel" aria-label="Sổ tay cố vấn của lớp" aria-busy={entries.loading}>
      <div className="workspace-panel-header">
        <h2>Sổ tay cố vấn của lớp {entries.data && <span className="workspace-count">{formatNumber(entries.data.total)}</span>}</h2>
      </div>
      {entries.data ? (
        entries.data.items.length > 0 ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng ghi nhận sổ tay của lớp">
            <table className="workspace-table workspace-stack-table advising-table">
              <thead><tr>
                <th scope="col">Ngày</th>
                <th scope="col">Loại</th>
                <th scope="col">Sinh viên</th>
                <th scope="col">Nội dung</th>
                <th scope="col">Người ghi</th>
              </tr></thead>
              <tbody>{entries.data.items.map(entry => (
                <tr key={entry.id}>
                  <td data-label="Ngày" className="workspace-tabular">{formatDay(entry.heldOn)}</td>
                  <td data-label="Loại"><EntryKindBadge kind={entry.kind} /></td>
                  <td data-label="Sinh viên">
                    {entry.student ? nameWithCode(entry.student.name, entry.student.code) : <span className="workspace-muted">—</span>}
                  </td>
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
        </> : <p className="workspace-empty">Lớp này chưa có ghi nhận họp lớp hoặc tư vấn học tập nào.</p>
      ) : entries.error === '' && <LoadingPanel />}
    </section>
  </>;
}
