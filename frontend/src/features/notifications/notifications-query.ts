import { listPath } from '../../shared/list-query';

export type NotificationState = '' | 'unread';

export type NotificationsQuery = {
  state: NotificationState;
  page: number;
};

export const emptyNotificationsQuery: NotificationsQuery = {
  state: '',
  page: 1,
};

export function notificationsPath({ state, page }: NotificationsQuery): string {
  return listPath('/notifications', { state }, page);
}
