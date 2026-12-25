import { StatusBadge } from './StatusBadge';
import { reviewStatuses } from './review-statuses';
import type { ReviewStatus } from './review-statuses';

export function ReviewStatusBadge({ status }: { status: ReviewStatus }) {
  const { label, tone } = reviewStatuses[status];
  return <StatusBadge tone={tone}>{label}</StatusBadge>;
}
