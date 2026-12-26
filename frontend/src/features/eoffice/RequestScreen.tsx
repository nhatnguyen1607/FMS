import { useState } from 'react';
import { DecisionBar } from '../../shared/DecisionBar';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { skipsDepartmentStep } from './eoffice-access';
import { stepResults } from './eoffice-api';
import type { RequestDetail, RequestStep } from './eoffice-api';
import { AbsenceNotice } from './AbsenceNotice';
import { CancelWaitingBadge, OverdueBadge, RequestStatusBadge } from './EOfficeParts';
import type { OpenView } from './EOfficeParts';
import { RequestDialogs } from './RequestDialogs';
import type { RequestDialogStep } from './RequestDialogs';
import { CancelReason, ClassChangeSection, RequestFacts } from './RequestFacts';
import { RequestForm } from './RequestForm';

export function RequestScreen({ requestId, personId, active, assignments, onOpen }: {
  requestId: string;
  personId: string;
  active: Assignment;
  assignments: readonly Assignment[];
  onOpen: OpenView;
}) {
  const detail = useServerData<RequestDetail>(`/requests/${requestId}`);
  const action = useAction();
  const [step, setStep] = useState<RequestDialogStep | null>(null);
  const [editing, setEditing] = useState(false);
  const [copying, setCopying] = useState(false);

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
        skipsDepartment={skipsDepartmentStep(active, assignments)}
        action={action}
        onDone={finishEditing}
        onCancel={cancelEditing} />
    </>;
  }

  if (copying) {
    return <RequestForm
      mode="create"
      copied={data}
      skipsDepartment={skipsDepartmentStep(active, assignments)}
      action={action}
      onDone={(_, id) => id && onOpen({ area: 'requests', id })}
      onCancel={() => setCopying(false)} />;
  }

  const { actions } = data;
  const hasSecondaryActions = actions.canSubmit || actions.canEdit || actions.canWithdraw || actions.canCopy || actions.canCancel || actions.canSettleCancel;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel record-card" aria-label="Chi tiết đơn từ">
      <div className="record-card-head">
        <div className="record-head-title">
          <h2>{data.title}</h2>
          <RequestStatusBadge status={data.status} />
          {data.current?.overdue && <OverdueBadge />}
          {data.cancelRequestedAt && data.status === 'APPROVED' && <CancelWaitingBadge />}
        </div>
        <RequestFacts request={data} />
      </div>

      {data.classChange && <ClassChangeSection change={data.classChange} check={data.classCheck} />}

      {(data.absence || data.cancelReason) && <div className="record-section">
        <CancelReason request={data} />
        {data.absence && <AbsenceNotice absence={data.absence} own={data.author.id === personId} />}
      </div>}

      <div className="record-body">
        <section className="record-section" aria-label="Nội dung đơn">
          <h3>Nội dung</h3>
          <p className="request-content">{data.content}</p>
        </section>

        <section className="record-section" aria-label="Trình tự duyệt">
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
      {actions.canCopy && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setCopying(true)}>Sao chép thành đơn mới</button>}
      {actions.canCancel && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('cancel')}>Xin hủy đơn</button>}
      {actions.canSettleCancel && <>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('confirm-cancel')}>Xác nhận hủy</button>
        <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('refuse-cancel')}>Giữ đơn</button>
      </>}
    </div>}

    {actions.canDecide && <DecisionBar label="Duyệt đơn từ" busy={busy} onReject={() => setStep('reject')} onApprove={() => setStep('approve')} />}

    {step && <RequestDialogs key={step} step={step} detail={data} isHead={active.role === 'DepartmentHead'} action={action} onDone={finishDialog} onClose={closeDialog} />}
  </>;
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
              {step.inPlace && ` (${roleLabels.Dean} duyệt thay)`}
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
