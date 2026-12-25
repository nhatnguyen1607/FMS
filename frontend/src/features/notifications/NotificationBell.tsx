import { Icon } from '../../shared/Icons';
import { describeUnreadBell, formatUnreadBadge } from './notification-text';
import './notifications.css';

export function NotificationBell({ unread, active, onOpen }: {
  unread: number;
  active: boolean;
  onOpen: () => void;
}) {
  const badge = formatUnreadBadge(unread);
  return <button
    className="workspace-button notification-bell"
    type="button"
    aria-label={describeUnreadBell(unread)}
    aria-current={active ? 'page' : undefined}
    onClick={onOpen}>
    <Icon name="bell" size={18} />
    {badge && <span className="notification-bell-count" aria-hidden="true">{badge}</span>}
  </button>;
}
