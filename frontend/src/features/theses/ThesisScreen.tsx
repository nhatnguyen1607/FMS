import { useState } from 'react';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import { DefencePanel } from './DefencePanel';
import { MilestoneSteps } from './MilestoneSteps';
import type { Attempt, ThesisDetail } from './theses-api';
import type { ThesisView } from './thesis-address';
import { ThesisDialog } from './ThesisDialogs';
import type { ThesisStep } from './ThesisDialogs';
import { ThesisStatusBadge } from './ThesisParts';

export function ThesisScreen({ thesisId, onOpen, onCancelled }: {
  thesisId: string; onOpen: (view: ThesisView) => void; onCancelled: (notice: string) => void;
}) {
  const detail = useServerData<ThesisDetail>(`/theses/${thesisId}`);
  const action = useAction();
  const [step, setStep] = useState<ThesisStep | null>(null);

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  const { attempts, can } = detail.data;
  const busy = action.busy || detail.loading;

  /** A cancelled registration is gone, so there is nothing left to show here. */
  function finish() {
    if (step === 'cancel') return onCancelled('Đã hủy đăng ký khóa luận.');
    setStep(null);
    detail.reload();
  }

  /** After a refusal the page may be out of date, so it is loaded again. */
  function close() {
    setStep(null);
    if (action.error) detail.reload();
  }

  return <>
    <ScreenMessages action={{ notice: action.notice, error: step === null ? action.error : '' }} sources={[detail]} />
    <ThesisHead detail={detail.data} />
    {(can.edit || can.chooseReviewer || can.cancel || can.recordFail || can.undoFail) && <div className="record-steps" role="group" aria-label="Quản lý khóa luận">
      {can.chooseReviewer && <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('reviewer')}>
        {detail.data.reviewer ? 'Đổi giảng viên phản biện' : 'Chọn giảng viên phản biện'}</button>}
      {can.edit && <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('edit')}>Sửa đề tài</button>}
      {can.undoFail && <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('undo-fail')}>Hoàn tác kết quả không đạt</button>}
      {can.cancel && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('cancel')}>Hủy đăng ký</button>}
      {can.recordFail && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('fail')}>Ghi nhận không đạt</button>}
    </div>}
    <MilestoneSteps detail={detail.data} busy={busy} onStep={setStep} />
    <DefencePanel detail={detail.data} onOpen={onOpen} />
    {attempts.length > 0 && <Attempts attempts={attempts} />}
    {step && <ThesisDialog key={step} step={step} source={detail} detail={detail.data} action={action} onDone={finish} onClose={close} />}
  </>;
}

function ThesisHead({ detail: { thesis, titleEn, reviewer, milestones } }: { detail: ThesisDetail }) {
  const failure = thesis.status === 'FAILED' ? milestones.find(({ note }) => note !== null)?.note : null;
  return <section className="workspace-panel record-head" aria-label="Thông tin khóa luận">
    <div className="record-head-title">
      <h2>{thesis.titleVi}</h2>
      <ThesisStatusBadge status={thesis.status} />
    </div>
    <p className="workspace-muted" lang="en">{titleEn}</p>
    <dl className="record-facts thesis-facts">
      <div><dt>Sinh viên</dt><dd>{thesis.studentName}</dd></div>
      <div><dt>Mã sinh viên</dt><dd>{thesis.studentCode}</dd></div>
      <div><dt>Học kỳ</dt><dd>{semesterName(thesis.semesterCode)}</dd></div>
      <div><dt>Bộ môn</dt><dd>{thesis.departmentName}</dd></div>
      <div><dt>Giảng viên hướng dẫn</dt><dd>{thesis.supervisor.name}</dd></div>
      <div><dt>Giảng viên phản biện</dt><dd>{reviewer?.name ?? <span className="workspace-muted">Chưa chọn</span>}</dd></div>
      <div><dt>Khoa</dt><dd>{thesis.facultyName}</dd></div>
      <div><dt>Hạn tiếp theo</dt><dd>{thesis.status === 'IN_PROGRESS' && thesis.dueOn ? formatDay(thesis.dueOn) : <span className="workspace-muted">—</span>}</dd></div>
    </dl>
    {failure && <p className="workspace-notice tone-danger"><strong>Lý do không đạt:</strong> {failure}</p>}
  </section>;
}

function Attempts({ attempts }: { attempts: Attempt[] }) {
  return <section className="workspace-panel thesis-attempts" aria-label="Các lần đăng ký khác">
    <div className="workspace-panel-header"><h2>Các lần đăng ký khác của sinh viên</h2></div>
    <table className="workspace-table workspace-stack-table">
      <thead><tr><th scope="col">Học kỳ</th><th scope="col">Đề tài</th><th scope="col">Kết quả</th><th scope="col">Lý do</th></tr></thead>
      <tbody>{attempts.map(attempt => <tr key={attempt.semesterCode}>
        <th scope="row">{semesterName(attempt.semesterCode)}</th>
        <td data-label="Đề tài">{attempt.titleVi}</td>
        <td data-label="Kết quả"><ThesisStatusBadge status={attempt.status} /></td>
        <td data-label="Lý do">{attempt.note ?? <span className="workspace-muted">—</span>}</td>
      </tr>)}</tbody>
    </table>
  </section>;
}
