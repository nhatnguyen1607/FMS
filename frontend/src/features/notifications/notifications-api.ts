import { api, appRequest } from '../../shared/api';
import type { Page } from '../../shared/list-query';

export type NotificationItem = {
  id: string;
  kind: string;
  recordType: string;
  recordId: string;
  recordName: string | null;
  openId: string;
  createdAt: string;
  readAt: string | null;
};

export type NotificationPage = Page<NotificationItem> & { unread: number };

export type UnreadCount = { unread: number };

export type NotificationTarget =
  | { kind: 'open'; href: string; open: () => void }
  | { kind: 'switch-scope' }
  | { kind: 'none' };

export function getUnreadCount(signal?: AbortSignal): Promise<UnreadCount> {
  return appRequest<UnreadCount>(`${api}/notifications/unread-count`, 'GET', undefined, signal);
}

export function markNotificationRead(id: string): Promise<void> {
  return appRequest<void>(`${api}/notifications/${id}/read`, 'POST');
}
