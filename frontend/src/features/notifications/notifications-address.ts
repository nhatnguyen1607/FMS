export const notificationsAddress = '/notifications';

export type NotificationsView = { area: 'notifications' };

/** Null when the address is not about notifications. */
export function readNotificationsAddress(pathname: string): NotificationsView | null {
  return pathname === notificationsAddress || pathname === `${notificationsAddress}/` ? { area: 'notifications' } : null;
}
