import { useState } from 'react';
import type { ComponentType } from 'react';
import type { Session } from '../../shared/session';
import { AlertsBlock } from './AlertsBlock';
import { DashboardCards } from './DashboardCards';
import { dashboardHeading, dashboardSubtitle, graduationRateNote } from './dashboard-words';
import { DepartmentHoursChart } from './DepartmentHoursChart';
import { LecturerWeekBlock } from './LecturerWeekBlock';
import { PendingApprovalsBlock } from './PendingApprovalsBlock';
import { useDashboardData } from './use-dashboard-data';
import './dashboard.css';

export type DashboardRequestDialogProps = {
  requestId: string;
  onDecided: () => void;
  onClose: () => void;
  onOpenFull: (href: string) => void;
};

export function DashboardPage({
  session,
  onOpenAddress,
  RequestDialog,
}: {
  session: Session;
  onOpenAddress: (href: string) => void;
  RequestDialog: ComponentType<DashboardRequestDialogProps>;
}) {
  const active = session.activeAssignment;
  const data = useDashboardData(active);
  const [reviewRequestId, setReviewRequestId] = useState<string | null>(null);

  const [hasDecided, setHasDecided] = useState(false);

  function reviewRequest(requestId: string) {
    setHasDecided(false);
    setReviewRequestId(requestId);
  }

  /** Somebody else may have decided in the meantime, so the lists are read again even without a decision here. */
  function closeReview() {
    setReviewRequestId(null);
    data.reloadRequests();
  }

  function finishReview() {
    setHasDecided(true);
    closeReview();
  }

  const cards = <DashboardCards data={data} onOpen={onOpenAddress} />;
  const chart = data.blocks.chart && <DepartmentHoursChart data={data} onOpen={onOpenAddress} />;
  const alerts = <AlertsBlock data={data} onOpen={onOpenAddress} />;
  const pending = <PendingApprovalsBlock data={data} onOpen={onOpenAddress} onReviewRequest={reviewRequest} />;
  const week = data.blocks.week && <LecturerWeekBlock data={data} onOpen={onOpenAddress} />;

  return <>
    <div className="workspace-page-heading">
      <div>
        <h1>{dashboardHeading}</h1>
        <p>{dashboardSubtitle(active)}</p>
      </div>
    </div>

    {hasDecided && <p className="workspace-success" role="status">Đã lưu quyết định của bạn về đơn.</p>}

    <div className="dashboard-grid">
      {active.role === 'Secretary' ? <>{pending}{cards}</> : <>{week}{cards}{chart}</>}
      {alerts}
      {active.role !== 'Secretary' && pending}
      {data.blocks.graduationNote && <p className="dashboard-block dashboard-footnote workspace-muted">
        {graduationRateNote.label}: <strong>{graduationRateNote.value}</strong> ({graduationRateNote.detail}).
      </p>}
    </div>

    {reviewRequestId !== null && (
      <RequestDialog
        requestId={reviewRequestId}
        onDecided={finishReview}
        onClose={closeReview}
        onOpenFull={onOpenAddress} />
    )}
  </>;
}
