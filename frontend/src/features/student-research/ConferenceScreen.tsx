import { useState } from 'react';
import { fileAddress } from '../../shared/api';
import { FormDialog } from '../../shared/Dialogs';
import { FieldProblem, isWrong, useFormProblems } from '../../shared/form-problems';
import { Icon } from '../../shared/Icons';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useUnsavedForm } from '../../shared/unsaved-changes';
import { useAction } from '../../shared/use-action';
import { ConferenceForm } from './ConferenceForm';
import type { ConferenceDetail } from './student-research-api';
import { checkPdfField, proceedingsFormBody } from './student-research-forms';
import {
  ApprovalProgress,
  OwnTurnBadge,
  ReviewDecisionActions,
  ReviewDecisionDialog,
  StudentResearchStateBadge,
} from './StudentResearchParts';
import type { ReviewDecisionStep } from './StudentResearchParts';

export function ConferenceScreen({ conferenceId }: { conferenceId: string }) {
  const detail = useServerData<ConferenceDetail>(`/conferences/${conferenceId}`);
  const action = useAction();
  const [editing, setEditing] = useState(false);
  const [decisionStep, setDecisionStep] = useState<ReviewDecisionStep | null>(null);
  const [uploadingProceedings, setUploadingProceedings] = useState(false);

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
    setUploadingProceedings(false);
    detail.reload();
  }

  function closeDialog() {
    setDecisionStep(null);
    setUploadingProceedings(false);
    if (action.error) detail.reload();
  }

  if (editing) {
    return <>
      <ScreenMessages action={{ notice: action.notice, error: '' }} sources={[detail]} />
      <ConferenceForm
        key={data.version}
        mode="edit"
        edited={data}
        action={action}
        onDone={finishEditing}
        onCancel={() => { setEditing(false); if (action.error) detail.reload(); }} />
    </>;
  }

  const { actions } = data;
  const hasSecondaryActions = actions.canEdit || actions.canUploadProceedings;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <article className="workspace-panel record-card" aria-label="Chi tiết hội thảo khoa học">
      <div className="record-card-head">
        <div className="record-head-title">
          <h2>{data.name}</h2>
          <StudentResearchStateBadge state={data.state} />
          {data.mayDecide && <OwnTurnBadge state={data.state} />}
        </div>
        {data.returnReason && (
          <p className="workspace-notice tone-danger" role="note">
            <strong>Lý do trả lại:</strong> {data.returnReason}
          </p>
        )}
        <dl className="record-facts">
          <div><dt>Ngày tổ chức</dt><dd className="workspace-tabular">{formatDay(data.heldOn)}</dd></div>
          <div><dt>Địa điểm</dt><dd>{data.place}</dd></div>
          <div><dt>Khoa</dt><dd>{data.faculty.name}</dd></div>
          <div><dt>Người lập</dt><dd>{data.createdBy}</dd></div>
          {data.planFile !== null && (
            <div>
              <dt>Kế hoạch hội thảo</dt>
              <dd>
                <a className="file-link" href={fileAddress(`/conferences/${data.id}/plan`)}>
                  <Icon name="document" size={17} />{data.planFile.name}
                </a>
              </dd>
            </div>
          )}
          <div>
            <dt>Kỷ yếu hội thảo</dt>
            <dd>
              {data.proceedingsFile
                ? <a className="file-link" href={fileAddress(`/conferences/${data.id}/proceedings`)}><Icon name="book" size={17} />{data.proceedingsFile.name}</a>
                : <span className="workspace-muted">Chưa có</span>}
            </dd>
          </div>
        </dl>
      </div>

      <ApprovalProgress
        state={data.state}
        endorsedBy={data.endorsedBy}
        endorsedAt={data.endorsedAt}
        approvedBy={data.approvedBy}
        approvedAt={data.approvedAt} />
    </article>

    {hasSecondaryActions && (
      <div className="record-steps" role="group" aria-label="Thao tác hội thảo">
        {actions.canEdit && (
          <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa</button>
        )}
        {actions.canUploadProceedings && (
          <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setUploadingProceedings(true)}>
            {data.proceedingsFile ? 'Thay kỷ yếu' : 'Tải kỷ yếu lên'}
          </button>
        )}
      </div>
    )}

    <ReviewDecisionActions
      label="Duyệt hội thảo khoa học"
      canEndorse={actions.canEndorse}
      canApprove={actions.canApprove}
      canReturn={actions.canReturn}
      busy={busy}
      onStep={setDecisionStep} />

    {decisionStep && (
      <ReviewDecisionDialog
        key={decisionStep}
        step={decisionStep}
        basePath="/conferences"
        id={data.id}
        name={data.name}
        version={data.version}
        subjectLabel="hội thảo"
        endorseNote="Kế hoạch hội thảo sẽ được chuyển cho Trưởng khoa duyệt."
        approveNote="Sau khi duyệt, mọi người trong Khoa có thể xem thông tin hội thảo."
        returnNote={`${data.createdBy} sẽ nhận được lý do trả lại, sửa kế hoạch rồi gửi duyệt lại từ đầu.`}
        action={action}
        onDone={finishDialog}
        onClose={closeDialog} />
    )}

    {uploadingProceedings && (
      <ProceedingsDialog
        detail={data}
        action={action}
        onDone={finishDialog}
        onClose={closeDialog} />
    )}
  </>;
}

function ProceedingsDialog({ detail, action, onDone, onClose }: {
  detail: ConferenceDetail;
  action: ReturnType<typeof useAction>;
  onDone: () => void;
  onClose: () => void;
}) {
  const replacing = detail.proceedingsFile !== null;
  const [file, setFile] = useState<File | null>(null);
  const { form, problems, check } = useFormProblems(checkPdfField(file));
  const releaseChanges = useUnsavedForm(file?.name ?? '');
  const [sent, setSent] = useState(false);

  function submit() {
    if (!check() || !file) return;
    setSent(true);
    void action.run({
      path: `/conferences/${detail.id}/proceedings`,
      method: 'POST',
      body: proceedingsFormBody(file, detail.version),
      success: replacing ? 'Đã thay kỷ yếu hội thảo.' : 'Đã tải kỷ yếu hội thảo lên.',
      onSuccess: () => {
        releaseChanges();
        onDone();
      },
    });
  }

  return <FormDialog
    heading={replacing ? 'Thay kỷ yếu' : 'Tải kỷ yếu lên'}
    confirmLabel={action.busy ? 'Đang tải…' : replacing ? 'Thay kỷ yếu' : 'Tải kỷ yếu lên'}
    busy={action.busy}
    error={sent ? action.error : ''}
    formRef={form}
    onSubmit={submit}
    onClose={onClose}>
    <p>Hội thảo: <strong>{detail.name}</strong></p>
    <label>{detail.proceedingsFile ? `Kỷ yếu mới (PDF), sẽ thay ${detail.proceedingsFile.name}` : 'Kỷ yếu hội thảo (PDF)'}
      <input
        type="file"
        accept="application/pdf,.pdf"
        disabled={action.busy}
        aria-invalid={isWrong(problems.file)}
        onChange={event => setFile(event.target.files?.[0] ?? null)} />
      <FieldProblem text={problems.file} />
    </label>
  </FormDialog>;
}
