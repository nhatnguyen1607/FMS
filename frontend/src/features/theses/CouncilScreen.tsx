import { useState } from 'react';
import { ConfirmDialog, ReasonDialog } from '../../shared/Dialogs';
import { formatNumber } from '../../shared/format-number';
import { ReviewStatusBadge } from '../../shared/ReviewStatus';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime, semesterName } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { CouncilForm } from './CouncilForm';
import { councilRoles, describeCouncilObstacle } from './theses-api';
import type { CouncilDetail, CouncilThesis } from './theses-api';
import type { ThesisView } from './thesis-address';
import { RecordLink } from './ThesisParts';

type Step = 'submit' | 'approve' | 'reject' | 'reopen';

export function CouncilScreen({ councilId, onOpen }: { councilId: string; onOpen: (view: ThesisView) => void }) {
  const path = `/thesis-councils/${councilId}`;
  const detail = useServerData<CouncilDetail>(path);
  const action = useAction();
  const [step, setStep] = useState<Step | null>(null);
  const [editing, setEditing] = useState(false);

  if (!detail.data) return <>
    <ScreenMessages action={action} sources={[detail]} />
    {detail.loading && <LoadingPanel />}
  </>;

  const { council, version, members, theses, can } = detail.data;
  const busy = action.busy || detail.loading;
  const obstacle = describeCouncilObstacle(detail.data);

  function move(next: Step, success: string, reason?: string) {
    void action.run({ path: `${path}/${next}`, method: 'POST', body: { reason, version }, success, onSuccess: detail.reload });
    setStep(null);
  }

  function save(content: object) {
    void action.run({ path, method: 'PUT', body: content, success: 'Đã lưu hội đồng.', onSuccess: () => { setEditing(false); detail.reload(); } });
  }

  return <>
    <ScreenMessages action={action} sources={[detail]} />
    <CouncilHead detail={detail.data} />
    {!editing && (can.edit || can.review || can.reopen) && <div className={`record-steps${can.review ? ' is-review' : ''}`} role="group" aria-label="Xử lý hội đồng">
      {can.edit && <>
        <button className="workspace-button workspace-primary" type="button" disabled={busy || obstacle !== null} onClick={() => setStep('submit')}>Gửi Trưởng khoa</button>
        <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa hội đồng</button>
        {obstacle && <p className="workspace-hint">{obstacle}</p>}
      </>}
      {can.review && <>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setStep('reject')}>Từ chối</button>
        <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setStep('approve')}>Duyệt</button>
      </>}
      {can.reopen && <button className="workspace-button" type="button" disabled={busy} onClick={() => setStep('reopen')}>Mở lại hội đồng</button>}
    </div>}
    {editing && can.edit
      ? <CouncilForm key={version} heading="Sửa hội đồng" initialSemesterId={council.semesterId} edited={detail.data} busy={busy} onSubmit={save} onCancel={() => setEditing(false)} />
      : <div className="council-content">
        <section className="workspace-panel" aria-label="Thành viên hội đồng">
          <div className="workspace-panel-header"><h2>Thành viên</h2></div>
          {members.length > 0
            ? <dl className="council-facts">{members.map(({ id, name, role }) => <div key={id}><dt>{councilRoles[role]}</dt><dd>{name}</dd></div>)}</dl>
            : <p className="workspace-empty">Chưa có thành viên.</p>}
        </section>
        <section className="workspace-panel" aria-label="Khóa luận của hội đồng">
          <div className="workspace-panel-header"><h2>Khóa luận bảo vệ</h2></div>
          {theses.length > 0 ? <CouncilTheses theses={theses} onOpen={onOpen} /> : <p className="workspace-empty">Chưa xếp khóa luận nào.</p>}
        </section>
      </div>}

    {step === 'submit' && <ConfirmDialog heading="Gửi Trưởng khoa duyệt" confirmLabel="Gửi" busy={busy} onClose={() => setStep(null)}
      onConfirm={() => move('submit', 'Đã gửi hội đồng cho Trưởng khoa.')}>
      <p>Gửi {council.name} với {formatNumber(members.length)} thành viên và {formatNumber(theses.length)} khóa luận.
        {council.defendsAt === null && ' Thời gian bảo vệ chưa đặt.'}{council.room === null && ' Phòng chưa đặt.'}</p>
    </ConfirmDialog>}
    {step === 'approve' && <ConfirmDialog heading="Duyệt hội đồng" confirmLabel="Duyệt" busy={busy} onClose={() => setStep(null)}
      onConfirm={() => move('approve', 'Đã duyệt hội đồng.')}>
      <p>Duyệt {council.name}. Sau đó thư ký nhập được điểm cho {formatNumber(theses.length)} khóa luận. Tên bạn và thời điểm duyệt được ghi vào lịch sử.</p>
    </ConfirmDialog>}
    {step === 'reject' && <ReasonDialog heading="Từ chối hội đồng" label="Lý do từ chối" confirmLabel="Từ chối" danger busy={busy} onClose={() => setStep(null)}
      onConfirm={reason => move('reject', 'Đã từ chối và báo cho Trưởng Bộ môn.', reason)}>
      <p>{council.departmentName} sẽ sửa lại rồi gửi lần nữa.</p>
    </ReasonDialog>}
    {step === 'reopen' && <ReasonDialog heading="Mở lại hội đồng" label="Lý do mở lại" confirmLabel="Mở lại" busy={busy} onClose={() => setStep(null)}
      onConfirm={reason => move('reopen', 'Đã mở lại. Hội đồng trở về bản nháp.', reason)}>
      <p>Hội đồng trở về bản nháp để {council.departmentName} sửa và gửi lại.</p>
    </ReasonDialog>}
  </>;
}

function CouncilHead({ detail: { council, reviewerName, reviewedAt, reviewNote } }: { detail: CouncilDetail }) {
  const missing = <span className="workspace-muted">Chưa đặt</span>;
  return <section className="workspace-panel record-head" aria-label="Thông tin hội đồng">
    <div className="record-head-title">
      <h2>{council.name}</h2>
      <ReviewStatusBadge status={council.status} />
    </div>
    <dl className="record-facts">
      <div><dt>Bộ môn</dt><dd>{council.departmentName}</dd></div>
      <div><dt>Học kỳ</dt><dd>{semesterName(council.semesterCode)}</dd></div>
      <div><dt>Thời gian bảo vệ</dt><dd>{council.defendsAt ? formatTime(council.defendsAt) : missing}</dd></div>
      <div><dt>Phòng</dt><dd>{council.room ?? missing}</dd></div>
    </dl>
    {reviewNote && reviewedAt && <p className={`workspace-notice tone-${council.status === 'REJECTED' ? 'danger' : 'warning'}`}>
      <strong>{council.status === 'REJECTED' ? 'Lý do từ chối' : 'Lý do mở lại'}:</strong> {reviewNote} <span className="workspace-muted">({reviewerName}, {formatTime(reviewedAt)})</span>
    </p>}
    {council.status === 'DEAN_APPROVED' && reviewedAt && <p className="workspace-notice tone-success">{reviewerName} đã duyệt lúc {formatTime(reviewedAt)}.</p>}
  </section>;
}

function CouncilTheses({ theses, onOpen }: { theses: CouncilThesis[]; onOpen: (view: ThesisView) => void }) {
  return <table className="workspace-table workspace-stack-table">
    <thead><tr><th scope="col">Sinh viên</th><th scope="col">Đề tài</th><th scope="col">Hướng dẫn</th><th scope="col">Phản biện</th><th scope="col">Điểm</th></tr></thead>
    <tbody>{theses.map(thesis => <tr key={thesis.id}>
      <th scope="row"><RecordLink view={{ area: 'theses', id: thesis.id }} onOpen={onOpen}>{thesis.studentName}</RecordLink><span className="student-code">{thesis.studentCode}</span></th>
      <td data-label="Đề tài">{thesis.titleVi}</td>
      <td data-label="Hướng dẫn">{thesis.supervisorName}</td>
      <td data-label="Phản biện">{thesis.reviewerName ?? <StatusBadge tone="warning">Chưa chọn</StatusBadge>}</td>
      <td data-label="Điểm">{thesis.hasScores ? 'Đã nhập' : <span className="workspace-muted">Chưa nhập</span>}</td>
    </tr>)}</tbody>
  </table>;
}
