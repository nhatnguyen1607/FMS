/** Two deciding buttons that stay anchored to the bottom edge on a phone. */
export function DecisionBar({ label, busy, onReject, onApprove, rejectLabel = 'Từ chối', approveLabel = 'Duyệt' }: {
  label: string;
  busy: boolean;
  onReject: () => void;
  onApprove: () => void;
  rejectLabel?: string;
  approveLabel?: string;
}) {
  return <div className="record-steps is-review" role="group" aria-label={label}>
    <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={onReject}>{rejectLabel}</button>
    <button className="workspace-button workspace-primary" type="button" disabled={busy} onClick={onApprove}>{approveLabel}</button>
  </div>;
}
