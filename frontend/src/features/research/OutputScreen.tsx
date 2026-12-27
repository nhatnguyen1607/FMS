import { useState } from 'react';
import { fileAddress } from '../../shared/api';
import { DecisionBar } from '../../shared/DecisionBar';
import { describeMissing } from '../../shared/faculty-numbers';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { roleLabels } from '../../shared/roles';
import { academicYearName, formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import type { AuthorDecision } from './author-requests';
import { AuthorDecisionDialog, OutputDialog } from './OutputDialogs';
import type { OutputStep } from './OutputDialogs';
import { authorRoles, categories, doiAddress } from './research-api';
import type { AuthorRequest, OutputDetail } from './research-api';
import { Hours, OutputStatusBadge } from './ResearchParts';

const returnLabel = 'Trả lại để bổ sung';

export function OutputScreen({ outputId, onLeft }: { outputId: string; onLeft: () => void }) {
  const detail = useServerData<OutputDetail>(`/research-outputs/${outputId}`);
  const action = useAction();
  const [step, setStep] = useState<OutputStep | null>(null);
  const [decision, setDecision] = useState<AuthorDecision | null>(null);

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  /** After a refusal the page may be out of date, so it is loaded again. */
  function close() {
    setStep(null);
    if (action.error) detail.reload();
  }

  function finish(done: OutputStep) {
    setStep(null);
    if (done === 'leave') onLeft();
    else detail.reload();
  }

  const busy = action.busy || detail.loading;

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <OutputHead detail={detail.data} />
    <OutputSteps detail={detail.data} busy={busy} onStep={setStep} />
    <div className="output-panels">
      <ReviewPanel detail={detail.data} />
      <HoursPanel detail={detail.data} />
    </div>
    {detail.data.can.decideAuthors && detail.data.requests.length > 0 && (
      <AuthorRequestsPanel requests={detail.data.requests} busy={busy} onDecide={setDecision} />
    )}
    <AuthorsPanel detail={detail.data} />
    {step && <OutputDialog key={step} step={step} detail={detail.data} action={action} onDone={() => finish(step)} onClose={close} />}
    {decision && <AuthorDecisionDialog key={`${decision.kind}:${decision.request.id}`} decision={decision} detail={detail.data}
      action={action} reloading={detail.loading}
      onDone={() => { setDecision(null); detail.reload(); }}
      onFailure={() => detail.reload()}
      onClose={() => setDecision(null)} />}
  </>;
}

function OutputSteps({ detail: { can }, busy, onStep }: { detail: OutputDetail; busy: boolean; onStep: (step: OutputStep) => void }) {
  const decision = can.approve ? 'approve' : can.verify ? 'verify' : null;
  const steps: { step: OutputStep; label: string; look: string }[] = [
    { step: 'return', label: returnLabel, look: ' workspace-danger' },
    { step: 'edit', label: 'Sửa kê khai', look: '' },
    { step: 'leave', label: 'Rút tên khỏi công trình', look: ' workspace-danger' },
  ];
  const others = steps.filter(({ step }) => can[step] && !(decision && step === 'return'));
  return <>
    {decision && <DecisionBar label="Xử lý công trình" busy={busy} rejectLabel={returnLabel} approveLabel={decision === 'approve' ? 'Duyệt' : 'Xác nhận minh chứng'}
      onReject={() => onStep('return')} onApprove={() => onStep(decision)} />}
    {others.length > 0 && <div className="record-steps" role="group" aria-label="Việc khác với công trình">
      {others.map(({ step, label, look }) => <button className={`workspace-button${look}`} type="button" key={step} disabled={busy} onClick={() => onStep(step)}>{label}</button>)}
    </div>}
  </>;
}

function OutputHead({ detail: { output, fileName, review } }: { detail: OutputDetail }) {
  const { content } = output;
  const address = content.doiOrCode && doiAddress(content.doiOrCode);
  const none = <span className="workspace-muted">Không có</span>;
  return <section className="workspace-panel record-head" aria-label="Thông tin công trình">
    <div className="record-head-title">
      <h2>{content.title}</h2>
      <OutputStatusBadge status={output.status} />
    </div>
    <dl className="record-facts">
      <div><dt>Loại công trình</dt><dd>{categories[content.category]}</dd></div>
      <div><dt>Năm học</dt><dd>{academicYearName(content.academicYear)}</dd></div>
      <div><dt>DOI hoặc mã số đề tài</dt><dd>{address ? <a href={address} target="_blank" rel="noreferrer">{content.doiOrCode}</a> : content.doiOrCode ?? none}</dd></div>
      <div><dt>ISSN hoặc ISBN</dt><dd>{content.issnIsbn ?? none}</dd></div>
      <div><dt>Người kê khai</dt><dd>{output.declaredBy.name}</dd></div>
      <div><dt>Khoa</dt><dd>{output.facultyName ?? none}</dd></div>
      <div><dt>Tổng số tác giả</dt><dd>{formatNumber(content.totalAuthors)}</dd></div>
      <div><dt>Minh chứng</dt><dd><a className="file-link" href={fileAddress(`/research-outputs/${output.id}/evidence`)}><Icon name="book" size={17} />{fileName}</a></dd></div>
    </dl>
    {output.status === 'REJECTED' && review.note && <p className="workspace-notice tone-danger"><strong>Cần bổ sung:</strong> {review.note}</p>}
  </section>;
}

function ReviewPanel({ detail: { output, review } }: { detail: OutputDetail }) {
  const steps = [
    { name: 'Kê khai', by: output.declaredBy.name, at: output.declaredAt },
    { name: 'Giáo vụ Khoa xác nhận', by: review.verifiedBy, at: review.verifiedAt },
    { name: 'Lãnh đạo Khoa duyệt', by: review.approvedBy, at: review.approvedAt },
  ];
  return <section className="workspace-panel" aria-label="Kiểm tra và duyệt">
    <div className="workspace-panel-header"><h2>Kiểm tra và duyệt</h2></div>
    <ol className="review-steps">
      {steps.map(({ name, by, at }) => <li key={name} className={at ? 'is-done' : ''}>
        <span className="review-mark">{at && <Icon name="check" size={14} />}</span>
        <div><strong>{name}</strong><p className="workspace-muted">{at ? `${by}, ${formatTime(at)}` : 'Chưa thực hiện'}</p></div>
      </li>)}
    </ol>
  </section>;
}

function HoursPanel({ detail: { output, hours } }: { detail: OutputDetail }) {
  return <section className="workspace-panel" aria-label="Giờ nghiên cứu">
    <div className="workspace-panel-header"><h2>Giờ nghiên cứu</h2></div>
    <dl className="hours-facts">
      <div><dt>Cả công trình</dt><dd><Hours value={hours.total} /></dd></div>
      {output.content.totalAuthors > 1 && <div><dt>Phần của tác giả chính</dt><dd><Hours value={hours.leadShare} />{hours.leadShare !== null && '%'}</dd></div>}
    </dl>
    <div className="hours-note workspace-hint">
      {hours.missing.length > 0 && <p>Còn thiếu số đã duyệt: {describeMissing(hours.missing)}.</p>}
      <p>{output.status === 'APPROVED' ? 'Giờ của công trình được tính vào năm học.' : 'Giờ chỉ được tính vào năm học sau khi công trình được duyệt.'}</p>
    </div>
  </section>;
}

function AuthorRequestsPanel({ requests, busy, onDecide }: {
  requests: readonly AuthorRequest[];
  busy: boolean;
  onDecide: (decision: AuthorDecision) => void;
}) {
  return <section className="workspace-panel research-requests" aria-label="Yêu cầu liên kết">
    <div className="workspace-panel-header">
      <h2>Yêu cầu liên kết</h2>
      <span className="workspace-count">{formatNumber(requests.length)}</span>
    </div>
    <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng yêu cầu liên kết">
      <table className="workspace-table workspace-stack-table">
        <thead><tr>
          <th scope="col">{roleLabels.Lecturer}</th>
          <th scope="col">Bộ môn</th>
          <th scope="col">Vai trò</th>
          <th scope="col">Gửi lúc</th>
          <th scope="col">Thao tác</th>
        </tr></thead>
        <tbody>{requests.map(request => <tr key={request.id}>
          <th scope="row">{request.name}</th>
          <td data-label="Bộ môn">{request.departmentName ?? <span className="workspace-muted">—</span>}</td>
          <td data-label="Vai trò">{authorRoles[request.role]}</td>
          <td data-label="Gửi lúc" className="workspace-tabular">{formatTime(request.requestedAt)}</td>
          <td data-label="Thao tác">
            <div className="workspace-inline">
              <button className="workspace-button workspace-danger" type="button" disabled={busy}
                aria-label={`Từ chối yêu cầu liên kết của ${request.name}`}
                onClick={() => onDecide({ kind: 'decline', request })}>Từ chối</button>
              <button className="workspace-button" type="button" disabled={busy}
                aria-label={`Xác nhận yêu cầu liên kết của ${request.name}`}
                onClick={() => onDecide({ kind: 'confirm', request })}>Xác nhận</button>
            </div>
          </td>
        </tr>)}</tbody>
      </table>
    </div>
  </section>;
}

function AuthorsPanel({ detail: { authors, output: { content } } }: { detail: OutputDetail }) {
  const others = content.totalAuthors - authors.length;
  return <section className="workspace-panel" aria-label="Tác giả đã liên kết">
    <div className="workspace-panel-header"><h2>Tác giả đã liên kết</h2></div>
    <table className="workspace-table workspace-stack-table">
      <thead><tr><th scope="col">Tác giả</th><th scope="col">Bộ môn</th><th scope="col">Vai trò</th><th scope="col" className="workspace-num">Giờ</th></tr></thead>
      <tbody>{authors.map(({ id, name, departmentName, role, hours }) => <tr key={id}>
        <th scope="row">{name}</th>
        <td data-label="Bộ môn">{departmentName ?? <span className="workspace-muted">—</span>}</td>
        <td data-label="Vai trò">{authorRoles[role]}</td>
        <td data-label="Giờ" className="workspace-num"><Hours value={hours} /></td>
      </tr>)}</tbody>
    </table>
    {others > 0 && <p className="workspace-hint authors-note">Còn {formatNumber(others)} tác giả chưa liên kết hoặc ở ngoài trường. Phần giờ của họ không cộng cho người khác.</p>}
  </section>;
}
