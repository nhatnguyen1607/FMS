import { useState } from 'react';
import type { ReactNode } from 'react';
import { AppLink } from '../../shared/AppLink';
import { DecisionBar } from '../../shared/DecisionBar';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import { formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { directDeanApprovalNotice, studentResearchStates } from '../../shared/student-research-words';
import type { StudentResearchState } from '../../shared/student-research-words';
import type { useAction } from '../../shared/use-action';
import { studentResearchAddress } from './student-research-address';
import type { StudentResearchView } from './student-research-address';

export type OpenStudentResearchView = (view: StudentResearchView) => void;
export type ReviewDecisionStep = 'endorse' | 'approve' | 'return';

export function ProjectLink({ id, onOpen, children }: { id: string; onOpen: OpenStudentResearchView; children: ReactNode }) {
  const view: StudentResearchView = { area: 'student-projects', id };
  return <AppLink className="record-link" href={studentResearchAddress(view)} onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function ConferenceLink({ id, onOpen, children }: { id: string; onOpen: OpenStudentResearchView; children: ReactNode }) {
  const view: StudentResearchView = { area: 'conferences', id };
  return <AppLink className="record-link" href={studentResearchAddress(view)} onFollow={() => onOpen(view)}>{children}</AppLink>;
}

export function StudentResearchStateBadge({ state }: { state: StudentResearchState }) {
  const { label, tone } = studentResearchStates[state];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}

/** What the person who looks at the record has to do next. */
export function OwnTurnBadge({ state }: { state: StudentResearchState }) {
  return <StatusBadge tone="warning">{state === 'SUBMITTED' ? 'Chờ bạn ghi kết quả' : 'Chờ bạn duyệt'}</StatusBadge>;
}

export function ApprovalProgress({ state, endorsedBy, endorsedAt, approvedBy, approvedAt }: {
  state: StudentResearchState;
  endorsedBy: string | null;
  endorsedAt: string | null;
  approvedBy: string | null;
  approvedAt: string | null;
}) {
  const directDeanApproved = approvedAt !== null && endorsedBy === null;
  const waitingEndorse = state === 'ENDORSING';
  const waitingApprove = state === 'APPROVING';
  const skippedEndorseWhileWaiting = waitingApprove && endorsedBy === null;

  return <section className="record-section" aria-label="Quá trình duyệt">
    <h3>Quá trình duyệt</h3>
    <ol className="review-steps">
      <li className={endorsedAt ? 'is-done' : waitingEndorse ? 'is-current' : ''}>
        <span className="review-mark">{endorsedAt && <Icon name="check" size={14} />}</span>
        <div>
          <strong>{roleLabels.ViceDean} mảng Nghiên cứu duyệt sơ bộ</strong>
          {endorsedAt && endorsedBy && (
            <p className="workspace-muted">{endorsedBy}, <span className="workspace-tabular">{formatTime(endorsedAt)}</span></p>
          )}
          {!endorsedAt && directDeanApproved && (
            <p className="workspace-hint">{directDeanApprovalNotice}</p>
          )}
          {!endorsedAt && !directDeanApproved && waitingEndorse && (
            <p className="workspace-muted">Đang chờ duyệt sơ bộ</p>
          )}
          {!endorsedAt && !directDeanApproved && skippedEndorseWhileWaiting && (
            <p className="workspace-hint">Không có {roleLabels.ViceDean} mảng Nghiên cứu khác để duyệt sơ bộ nên chuyển thẳng đến {roleLabels.Dean}.</p>
          )}
          {!endorsedAt && !directDeanApproved && !waitingEndorse && !skippedEndorseWhileWaiting && (
            <p className="workspace-muted">Chưa duyệt sơ bộ</p>
          )}
        </div>
      </li>
      <li className={approvedAt ? 'is-done' : waitingApprove ? 'is-current' : ''}>
        <span className="review-mark">{approvedAt && <Icon name="check" size={14} />}</span>
        <div>
          <strong>{roleLabels.Dean} duyệt</strong>
          {approvedAt && approvedBy ? (
            <p className="workspace-muted">{approvedBy}, <span className="workspace-tabular">{formatTime(approvedAt)}</span></p>
          ) : waitingApprove ? (
            <p className="workspace-muted">Đang chờ duyệt</p>
          ) : (
            <p className="workspace-muted">Chưa duyệt</p>
          )}
        </div>
      </li>
    </ol>
  </section>;
}

export function ReviewDecisionActions({ label, canEndorse, canApprove, canReturn, busy, onStep }: {
  label: string;
  canEndorse: boolean;
  canApprove: boolean;
  canReturn: boolean;
  busy: boolean;
  onStep: (step: ReviewDecisionStep) => void;
}) {
  if (!canEndorse && !canApprove && !canReturn) return null;
  if ((canEndorse || canApprove) && canReturn) {
    return <DecisionBar
      label={label}
      busy={busy}
      rejectLabel="Trả lại"
      approveLabel={canEndorse ? 'Duyệt sơ bộ' : 'Duyệt'}
      onReject={() => onStep('return')}
      onApprove={() => onStep(canEndorse ? 'endorse' : 'approve')} />;
  }
  return <div className="record-steps" role="group" aria-label={label}>
    {canEndorse && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => onStep('endorse')}>Duyệt sơ bộ</button>}
    {canApprove && <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => onStep('approve')}>Duyệt</button>}
    {canReturn && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => onStep('return')}>Trả lại</button>}
  </div>;
}

export function ReviewDecisionDialog({
  step,
  basePath,
  id,
  name,
  version,
  subjectLabel,
  endorseNote,
  approveNote,
  returnNote,
  action,
  onDone,
  onClose,
}: {
  step: ReviewDecisionStep;
  basePath: '/student-projects' | '/conferences';
  id: string;
  name: string;
  version: string;
  subjectLabel: string;
  endorseNote: string;
  approveNote: string;
  returnNote: string;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const [sent, setSent] = useState(false);
  const shared = { busy: action.busy, error: sent ? action.error : '', onClose };

  function send(path: string, body: unknown, success: string) {
    setSent(true);
    void action.run({ path: `${basePath}/${id}${path}`, method: 'POST', body, success, onSuccess: onDone });
  }

  if (step === 'endorse') {
    return <ConfirmDialog
      heading={`Duyệt sơ bộ ${subjectLabel}`}
      confirmLabel="Duyệt sơ bộ"
      {...shared}
      onConfirm={() => send('/endorse', { version }, `Đã duyệt sơ bộ ${subjectLabel}.`)}>
      <p>Duyệt sơ bộ <strong>{name}</strong>? {endorseNote}</p>
    </ConfirmDialog>;
  }
  if (step === 'approve') {
    return <ConfirmDialog
      heading={`Duyệt ${subjectLabel}`}
      confirmLabel="Duyệt"
      {...shared}
      onConfirm={() => send('/approve', { version }, `Đã duyệt ${subjectLabel}.`)}>
      <p>Duyệt <strong>{name}</strong>? {approveNote}</p>
    </ConfirmDialog>;
  }
  return <ReasonDialog
    heading={`Trả lại ${subjectLabel}`}
    label="Lý do trả lại"
    confirmLabel="Trả lại"
    danger
    {...shared}
    onConfirm={reason => send('/return', { reason, version }, `Đã trả lại ${subjectLabel}.`)}>
    <p>{returnNote}</p>
  </ReasonDialog>;
}
