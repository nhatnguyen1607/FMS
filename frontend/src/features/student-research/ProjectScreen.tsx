import { useState } from 'react';
import { fileAddress } from '../../shared/api';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { academicYearName, formatDay, formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { studentResearchStateLabels } from '../../shared/student-research-words';
import { useAction } from '../../shared/use-action';
import { ProjectDialogs } from './ProjectDialogs';
import type { ProjectActionStep } from './ProjectDialogs';
import { ProjectForm } from './ProjectForm';
import type { ResultCorrection, StudentProjectDetail } from './student-research-api';
import {
  ApprovalProgress,
  OwnTurnBadge,
  ReviewDecisionActions,
  ReviewDecisionDialog,
  StudentResearchStateBadge,
} from './StudentResearchParts';
import type { ReviewDecisionStep } from './StudentResearchParts';

export function ProjectScreen({ projectId }: { projectId: string }) {
  const detail = useServerData<StudentProjectDetail>(`/student-projects/${projectId}`);
  const action = useAction();
  const [editing, setEditing] = useState(false);
  const [decisionStep, setDecisionStep] = useState<ReviewDecisionStep | null>(null);
  const [actionStep, setActionStep] = useState<ProjectActionStep | null>(null);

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
    setDecisionStep(null);
    setActionStep(null);
    detail.reload();
  }

  function closeDialog() {
    setDecisionStep(null);
    setActionStep(null);
    if (action.error) detail.reload();
  }

  if (editing) {
    return <>
      <ScreenMessages action={{ notice: action.notice, error: '' }} sources={[detail]} />
      <ProjectForm
        key={data.version}
        mode="edit"
        edited={data}
        action={action}
        onDone={finishEditing}
        onCancel={() => { setEditing(false); if (action.error) detail.reload(); }} />
    </>;
  }

  const { actions } = data;
  const orderedMembers = [...data.members].sort((a, b) => Number(b.isLeader) - Number(a.isLeader));
  const hasSecondaryActions = actions.canEdit || actions.canSubmitReport || actions.canRecordResult || actions.canCorrectResult;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel record-card" aria-label="Chi tiết đề tài sinh viên nghiên cứu">
      <div className="record-card-head">
        <div className="record-head-title">
          <h2>{data.title}</h2>
          <StudentResearchStateBadge state={data.state} />
          {data.overdue && <StatusBadge tone="danger">Quá hạn</StatusBadge>}
          {data.mayDecide && <OwnTurnBadge state={data.state} />}
        </div>
        {data.returnReason && (
          <p className="workspace-notice tone-danger" role="note">
            <strong>Lý do trả lại:</strong> {data.returnReason}
          </p>
        )}
        <dl className="record-facts">
          <div><dt>Năm học</dt><dd className="workspace-tabular">{academicYearName(data.academicYear)}</dd></div>
          <div><dt>Giảng viên hướng dẫn</dt><dd>{data.supervisor.name}</dd></div>
          <div><dt>Bộ môn</dt><dd>{data.department?.name ?? <span className="workspace-muted">—</span>}</dd></div>
          <div><dt>Khoa</dt><dd>{data.faculty.name}</dd></div>
          <div><dt>Hạn nghiệm thu</dt><dd className="workspace-tabular">{formatDay(data.dueOn)}</dd></div>
          <div><dt>Ngày đăng ký</dt><dd className="workspace-tabular">{formatTime(data.createdAt)}</dd></div>
          <div>
            <dt>Báo cáo nghiệm thu</dt>
            <dd>
              {data.reportFile
                ? <a className="file-link" href={fileAddress(`/student-projects/${data.id}/report`)}><Icon name="document" size={17} />{data.reportFile.name}</a>
                : <span className="workspace-muted">Chưa có</span>}
            </dd>
          </div>
          <div>
            <dt>Biên bản nghiệm thu</dt>
            <dd>
              {data.minutesFile
                ? <a className="file-link" href={fileAddress(`/student-projects/${data.id}/minutes`)}><Icon name="document" size={17} />{data.minutesFile.name}</a>
                : <span className="workspace-muted">Chưa có</span>}
            </dd>
          </div>
        </dl>
      </div>

      <div className="record-body">
        <section className="record-section" aria-label="Nhóm sinh viên">
          <h3>Nhóm sinh viên ({orderedMembers.length})</h3>
          <div className="sr-member-table">
            <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng nhóm sinh viên">
              <table className="workspace-table workspace-stack-table sr-table">
                <thead><tr>
                  <th scope="col">Sinh viên</th>
                  <th scope="col">Lớp</th>
                  <th scope="col">Vai trò</th>
                </tr></thead>
                <tbody>{orderedMembers.map(member => (
                  <tr key={member.id}>
                    <th scope="row">{nameWithCode(member.name, member.code)}</th>
                    <td data-label="Lớp">{member.className ?? <span className="workspace-muted">—</span>}</td>
                    <td data-label="Vai trò">
                      {member.isLeader
                        ? <StatusBadge tone="info">Trưởng nhóm</StatusBadge>
                        : <span className="workspace-muted">Thành viên</span>}
                    </td>
                  </tr>
                ))}</tbody>
              </table>
            </div>
          </div>
        </section>

        <ApprovalProgress
          state={data.state}
          endorsedBy={data.endorsedBy}
          endorsedAt={data.endorsedAt}
          approvedBy={data.approvedBy}
          approvedAt={data.approvedAt} />
      </div>
      {data.corrections.length > 0 && <Corrections projectId={data.id} corrections={data.corrections} />}
    </article>

    {hasSecondaryActions && (
      <div className="record-steps" role="group" aria-label="Thao tác đề tài">
        {actions.canEdit && (
          <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa</button>
        )}
        {actions.canSubmitReport && (
          <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setActionStep('report')}>
            {data.reportFile ? 'Thay báo cáo' : 'Nộp báo cáo'}
          </button>
        )}
        {actions.canRecordResult && (
          <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setActionStep('result')}>
            Ghi kết quả
          </button>
        )}
        {actions.canCorrectResult && (
          <button className="workspace-button" type="button" disabled={busy} onClick={() => setActionStep('correction')}>
            Sửa kết quả
          </button>
        )}
      </div>
    )}

    <ReviewDecisionActions
      label="Duyệt đề tài sinh viên nghiên cứu"
      canEndorse={actions.canEndorse}
      canApprove={actions.canApprove}
      canReturn={actions.canReturn}
      busy={busy}
      onStep={setDecisionStep} />

    {decisionStep && (
      <ReviewDecisionDialog
        key={decisionStep}
        step={decisionStep}
        basePath="/student-projects"
        id={data.id}
        name={data.title}
        version={data.version}
        subjectLabel="đề tài"
        endorseNote="Đề tài sẽ được chuyển cho Trưởng khoa duyệt."
        approveNote="Sau khi duyệt, nhóm sinh viên bắt đầu thực hiện đề tài."
        returnNote={`${data.supervisor.name} sẽ nhận được lý do trả lại, sửa đề tài rồi gửi duyệt lại từ đầu.`}
        action={action}
        onDone={finishDialog}
        onClose={closeDialog} />
    )}

    {actionStep && (
      <ProjectDialogs
        key={actionStep}
        step={actionStep}
        detail={data}
        action={action}
        onDone={finishDialog}
        onClose={closeDialog} />
    )}
  </>;
}

function Corrections({ projectId, corrections }: { projectId: string; corrections: ResultCorrection[] }) {
  return <section className="record-section" aria-label="Các lần sửa kết quả">
    <h3>Các lần sửa kết quả</h3>
    <ul className="sr-corrections">
      {corrections.map(correction => <li key={correction.id}>
        <strong>{correction.before === correction.after
          ? 'Thay biên bản, giữ nguyên kết quả'
          : `${studentResearchStateLabels[correction.before]} thành ${studentResearchStateLabels[correction.after]}`}</strong>
        <span className="workspace-muted">
          {correction.correctedBy ?? '—'}, <span className="workspace-tabular">{formatTime(correction.correctedAt)}</span>
        </span>
        <span>Lý do: {correction.reason}</span>
        {correction.replacedMinutes && <span>Biên bản trước khi sửa: <a
          className="file-link"
          href={fileAddress(`/student-projects/${projectId}/corrections/${correction.id}/minutes`)}><Icon name="document" size={17} />{correction.replacedMinutes.name}</a></span>}
      </li>)}
    </ul>
  </section>;
}
