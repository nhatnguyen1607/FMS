import { roleLabels } from '../../shared/roles';
import { authorRoles } from './research-api';
import type { AuthorRequest, OutputMatch, OutputStatus, OutputSummary, OwnRequest } from './research-api';

export type MatchState =
  | { kind: 'own'; text: string }
  | { kind: 'waiting'; text: string }
  | { kind: 'approved'; text: string }
  | { kind: 'full'; text: string }
  | { kind: 'can-request' };

/** Decides what to show for a matching output. A waiting request always takes precedence over later status or capacity checks. */
export function matchStateOf(match: Pick<OutputMatch, 'isOwn' | 'isWaiting' | 'status' | 'linkedAuthors' | 'content' | 'declaredBy'>): MatchState {
  if (match.isOwn) return { kind: 'own', text: 'Bạn đã có tên trong công trình này.' };
  if (match.isWaiting) return { kind: 'waiting', text: `Đang chờ ${match.declaredBy} xác nhận` };
  if (match.status === 'APPROVED') {
    return {
      kind: 'approved',
      text: `Công trình đã được duyệt. ${roleLabels.Dean} hoặc ${roleLabels.ViceDean} cần trả lại trước khi thêm tác giả.`,
    };
  }
  if (match.linkedAuthors >= match.content.totalAuthors) {
    return {
      kind: 'full',
      text: `Công trình đã đủ số tác giả đã khai. Hãy nhờ ${match.declaredBy} sửa tổng số tác giả.`,
    };
  }
  return { kind: 'can-request' };
}

export function joinRequestedNotice(declaredBy: string): string {
  return `Đã gửi yêu cầu. ${declaredBy} cần xác nhận trước khi bạn có tên trong công trình.`;
}

export type AuthorDecisionKind = 'confirm' | 'decline';
export type AuthorDecision = { kind: AuthorDecisionKind; request: AuthorRequest };

export type AuthorDecisionCopy = {
  heading: string;
  confirmLabel: string;
  danger: boolean;
  endpoint: string;
  message: string;
  recheckNotice: string | null;
  success: string;
};

export function describeAuthorDecision(kind: AuthorDecisionKind, request: Pick<AuthorRequest, 'id' | 'name' | 'role'>, outputStatus: OutputStatus): AuthorDecisionCopy {
  const roleName = authorRoles[request.role].toLocaleLowerCase('vi-VN');
  if (kind === 'confirm') {
    return {
      heading: 'Xác nhận đồng tác giả',
      confirmLabel: 'Xác nhận',
      danger: false,
      endpoint: `/authors/${request.id}/confirm`,
      message: `Xác nhận ${request.name} là ${roleName} của công trình này?`,
      recheckNotice: outputStatus === 'VERIFIED'
        ? `Công trình đã được xác nhận minh chứng. Sau khi xác nhận tác giả, công trình sẽ chuyển về chờ ${roleLabels.Secretary} kiểm tra lại.`
        : null,
      success: `Đã xác nhận ${request.name} là tác giả của công trình.`,
    };
  }
  return {
    heading: 'Từ chối yêu cầu liên kết',
    confirmLabel: 'Từ chối',
    danger: true,
    endpoint: `/authors/${request.id}/decline`,
    message: `Từ chối yêu cầu liên kết của ${request.name} (${roleName})? Người gửi sẽ nhận được thông báo và không có tên trong công trình.`,
    recheckNotice: null,
    success: `Đã từ chối yêu cầu liên kết của ${request.name}.`,
  };
}

export function describeWithdrawRequest(request: Pick<OwnRequest, 'id' | 'title' | 'declaredBy'>): {
  heading: string;
  confirmLabel: string;
  endpoint: string;
  message: string;
  success: string;
} {
  return {
    heading: 'Rút yêu cầu liên kết',
    confirmLabel: 'Rút yêu cầu',
    endpoint: `/research-outputs/${request.id}/join`,
    message: `Rút yêu cầu liên kết vào công trình ${request.title} do ${request.declaredBy} kê khai?`,
    success: 'Đã rút yêu cầu liên kết.',
  };
}

/** Since authors cannot verify or approve their own output, mayDecide with an ownRole means a co-author request waits for the declarer. */
export function describeWaitingBadge({ mayDecide, ownRole, status }: Pick<OutputSummary, 'mayDecide' | 'ownRole' | 'status'>): string | null {
  if (!mayDecide) return null;
  if (ownRole !== null) return 'Có yêu cầu liên kết';
  return status === 'PENDING' ? 'Chờ bạn kiểm tra' : 'Chờ bạn duyệt';
}
