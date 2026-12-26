import { useState } from 'react';
import { api } from '../../shared/api';
import { formatMoney } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { requestKindLabels } from '../../shared/request-words';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, formatTime, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { describePeriods, weekdayName } from '../../shared/timetable';
import { useAction } from '../../shared/use-action';
import { isDepartmentHeadForOwnRequest } from './eoffice-access';
import { stepResults, timetableNotice } from './eoffice-api';
import type { ClassChangeDetail, ClassCheck, RequestDetail, RequestStep } from './eoffice-api';
import { OverdueBadge, RequestStatusBadge } from './EOfficeParts';
import { weekdayOf } from './request-form';
import { RequestDialogs } from './RequestDialogs';
import type { RequestDialogStep } from './RequestDialogs';
import { RequestForm } from './RequestForm';

export function RequestScreen({ requestId, active, assignments }: {
  requestId: string;
  active: Assignment;
  assignments: readonly Assignment[];
}) {
  const detail = useServerData<RequestDetail>(`/requests/${requestId}`);
  const action = useAction();
  const [step, setStep] = useState<RequestDialogStep | null>(null);
  const [editing, setEditing] = useState(false);

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const data = detail.data;
  // What is on screen may be out of date after a reload that failed.
  const busy = action.busy || detail.loading || detail.error !== '';

  function closeDialog() {
    setStep(null);
    if (action.error) detail.reload();
  }

  function finishDialog() {
    setStep(null);
    detail.reload();
  }

  function finishEditing() {
    setEditing(false);
    detail.reload();
  }

  function cancelEditing() {
    setEditing(false);
    if (action.error) detail.reload();
  }

  if (editing) {
    return <>
      <ScreenMessages action={{ notice: action.notice, error: '' }} sources={[detail]} />
      <RequestForm
        key={data.version}
        mode="edit"
        edited={data}
        isDepartmentHead={isDepartmentHeadForOwnRequest(active, assignments)}
        action={action}
        onDone={finishEditing}
        onCancel={cancelEditing} />
    </>;
  }

  const { actions } = data;
  const hasSecondaryActions = actions.canSubmit || actions.canEdit || actions.canWithdraw;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel request-card" aria-label="Chi tiết đơn từ">
      <div className="request-head">
        <div className="record-head-title">
          <h2>{data.title}</h2>
          <RequestStatusBadge status={data.status} />
          {data.current?.overdue && <OverdueBadge />}
        </div>
        <dl className="record-facts">
          <div><dt>Mã đơn</dt><dd className="workspace-tabular">{data.code}</dd></div>
          <div><dt>Loại đơn</dt><dd>{requestKindLabels[data.kind]}</dd></div>
          <div><dt>Người tạo</dt><dd>{data.author.name}</dd></div>
          <div><dt>Khoa</dt><dd>{data.faculty.name}</dd></div>
          <div><dt>Bộ môn</dt><dd>{data.department?.name ?? <span className="workspace-muted">—</span>}</dd></div>
          <div><dt>Ngày tạo</dt><dd className="workspace-tabular">{formatTime(data.createdAt)}</dd></div>
          {(data.startsOn && data.endsOn) && (
            <div><dt>Thời gian</dt><dd className="workspace-tabular">{formatDay(data.startsOn)} – {formatDay(data.endsOn)}</dd></div>
          )}
          {data.amount !== null && (
            <div><dt>Số tiền đề nghị</dt><dd className="workspace-tabular">{formatMoney(data.amount)}</dd></div>
          )}
          {data.student && (
            <div><dt>Sinh viên</dt><dd>{data.student.name} <span className="workspace-muted workspace-tabular">({data.student.code})</span></dd></div>
          )}
          <div>
            <dt>Tệp đính kèm</dt>
            <dd>
              {data.fileName
                ? <a className="file-link" href={`${api}/requests/${data.id}/file`}><Icon name="document" size={17} />{data.fileName}</a>
                : <span className="workspace-muted">Không có</span>}
            </dd>
          </div>
        </dl>
      </div>

      {data.classChange && <ClassChangeSection change={data.classChange} check={data.classCheck} />}

      <div className="request-body-grid">
        <section className="request-section" aria-label="Nội dung đơn">
          <h3>Nội dung</h3>
          <p className="request-content">{data.content}</p>
        </section>

        <section className="request-section" aria-label="Trình tự duyệt">
          <h3>Trình tự duyệt</h3>
          {data.steps.length > 0
            ? <StepsList steps={data.steps} currentStepNo={data.current?.stepNo ?? null} />
            : <p className="workspace-muted">Đơn chưa được gửi duyệt.</p>}
        </section>
      </div>
    </article>

    {hasSecondaryActions && <div className="record-steps" role="group" aria-label="Thao tác đơn từ">
      {actions.canSubmit && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('submit')}>Gửi duyệt</button>}
      {actions.canEdit && <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa</button>}
      {actions.canWithdraw && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('withdraw')}>Rút đơn</button>}
    </div>}

    {actions.canDecide && <div className="record-steps is-review" role="group" aria-label="Duyệt đơn từ">
      <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('reject')}>Từ chối</button>
      <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('approve')}>Duyệt</button>
    </div>}

    {step && <RequestDialogs key={step} step={step} detail={data} action={action} onDone={finishDialog} onClose={closeDialog} />}
  </>;
}

function describeDate(day: string): string {
  return `${weekdayName(weekdayOf(day))}, ${formatDay(day)}`;
}

function ClassChangeSection({ change, check }: { change: ClassChangeDetail; check: ClassCheck | null }) {
  const oldLabel = `${describeDate(change.oldDate)}, ${describePeriods({ firstPeriod: change.oldFirstPeriod, lastPeriod: change.oldLastPeriod })}`;
  const newLabel = `${describeDate(change.newDate)}, ${describePeriods({ firstPeriod: change.newFirstPeriod, lastPeriod: change.newLastPeriod })}, phòng ${change.newRoom}`;

  return <section className="request-section" aria-label="Chi tiết đổi lịch giảng">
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

function StepsList({ steps, currentStepNo }: { steps: readonly RequestStep[]; currentStepNo: number | null }) {
  return <ol className="review-steps">
    {steps.map(step => {
      const isApproved = step.result === 'APPROVED';
      const isRejected = step.result === 'REJECTED';
      const isCurrent = step.stepNo === currentStepNo;
      const itemClass = isApproved ? 'is-done' : isRejected ? 'is-returned' : isCurrent ? 'is-current' : '';

      return <li key={step.stepNo} className={itemClass}>
        <span className="review-mark">
          {isApproved && <Icon name="check" size={14} />}
          {isRejected && <Icon name="cross" size={14} />}
        </span>
        <div>
          <div className="request-step-head">
            <strong>{roleLabels[step.role]}</strong>
            {step.result && <StatusBadge tone={stepResults[step.result].tone}>{stepResults[step.result].label}</StatusBadge>}
            {isCurrent && step.overdue && <OverdueBadge />}
          </div>
          {step.decidedAt && (
            <p className="workspace-muted">
              {step.decidedBy ?? '—'}
              {step.byDelegation && ' (theo ủy quyền)'}
              , <span className="workspace-tabular">{formatTime(step.decidedAt)}</span>
            </p>
          )}
          {!step.decidedAt && step.receivedAt && (
            <p className="workspace-muted">Nhận lúc <span className="workspace-tabular">{formatTime(step.receivedAt)}</span>{isCurrent && ' · Đang chờ duyệt'}</p>
          )}
          {!step.decidedAt && !step.receivedAt && (
            <p className="workspace-muted">Chưa chuyển đến</p>
          )}
          {step.reason && <p className="request-step-reason">Lý do: {step.reason}</p>}
        </div>
      </li>;
    })}
  </ol>;
}
