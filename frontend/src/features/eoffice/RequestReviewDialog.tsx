import { useState } from 'react';
import { AppLink } from '../../shared/AppLink';
import { Dialog } from '../../shared/Dialogs';
import { SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import { eofficeAddress } from './eoffice-address';
import type { RequestDetail } from './eoffice-api';
import { CancelWaitingBadge, OverdueBadge, RequestStatusBadge } from './EOfficeParts';
import { RequestDialogs } from './RequestDialogs';
import { AbsenceNotice } from './AbsenceNotice';
import { CancelReason, ClassChangeSection, RequestFacts } from './RequestFacts';

/** Shows a request in short above another screen and lets the person decide on it there. */
export function RequestReviewDialog({ requestId, onDecided, onClose, onOpenFull }: {
  requestId: string;
  onDecided: () => void;
  onClose: () => void;
  onOpenFull: (href: string) => void;
}) {
  const detail = useServerData<RequestDetail>(`/requests/${requestId}`);
  const action = useAction();
  const [decision, setDecision] = useState<'approve' | 'reject' | 'confirm-cancel' | 'refuse-cancel' | null>(null);
  const request = detail.data;
  // What is shown may be out of date after a reload that failed.
  const busy = detail.loading || detail.error !== '';
  const fullHref = eofficeAddress({ area: 'requests', id: requestId });

  function returnToReview() {
    setDecision(null);
    if (action.error) detail.reload();
  }

  if (request && decision)
    return <RequestDialogs key={decision} step={decision} detail={request} action={action} onDone={onDecided} onClose={returnToReview} />;

  return <Dialog key="review" heading={request?.title ?? 'Xem và duyệt đơn'} onClose={onClose}>
    {detail.error && <SourceErrors sources={[detail]} />}
    {!request && detail.loading && <p className="workspace-muted" role="status">Đang tải dữ liệu…</p>}
    {request && <div className="request-review">
      <div className="record-head-title">
        <RequestStatusBadge status={request.status} />
        {request.current?.overdue && <OverdueBadge />}
        {request.actions.canSettleCancel && <CancelWaitingBadge />}
      </div>
      <RequestFacts request={request} />
      {request.classChange && <ClassChangeSection change={request.classChange} check={request.classCheck} />}
      {request.absence && <AbsenceNotice absence={request.absence} />}
      <CancelReason request={request} />
      <p className="request-content">{request.content}</p>
      <AppLink className="record-link" href={fullHref} onFollow={() => onOpenFull(fullHref)}>Mở chi tiết đơn</AppLink>
      {!request.actions.canDecide && !request.actions.canSettleCancel && <p className="workspace-muted">Đơn này không còn chờ bạn duyệt.</p>}
    </div>}
    <div className="workspace-inline">
      {request?.actions.canDecide && <>
        <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={() => setDecision('approve')}>Duyệt</button>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setDecision('reject')}>Từ chối</button>
      </>}
      {request?.actions.canSettleCancel && <>
        <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => setDecision('confirm-cancel')}>Xác nhận hủy</button>
        <button className="workspace-button" type="button" disabled={busy} onClick={() => setDecision('refuse-cancel')}>Giữ đơn</button>
      </>}
      <button className="workspace-button" type="button" onClick={onClose}>Đóng</button>
    </div>
  </Dialog>;
}
