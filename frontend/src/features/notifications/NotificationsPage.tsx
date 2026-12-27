import { useAddressQuery } from '../../shared/address-query';
import { notificationsAddress } from './notifications-address';
import type { NotificationItem, NotificationTarget } from './notifications-api';
import { emptyNotificationsQuery } from './notifications-query';
import { NotificationsScreen } from './NotificationsScreen';
import './notifications.css';

export function NotificationsPage({ resolveTarget, onUnreadChange }: {
  resolveTarget: (item: Pick<NotificationItem, 'recordType' | 'openId' | 'recordName'>) => NotificationTarget;
  onUnreadChange: () => void;
}) {
  const [query, setQuery] = useAddressQuery(notificationsAddress, emptyNotificationsQuery);

  return <>
    <div className="workspace-page-heading">
      <div>
        <h1>Thông báo</h1>
        <p>Cập nhật về phân công giảng dạy, khóa luận, nghiên cứu, đề cương, giờ chuẩn, đơn từ, phòng Lab và cố vấn học tập</p>
      </div>
    </div>
    <NotificationsScreen query={query} onQueryChange={setQuery} resolveTarget={resolveTarget} onUnreadChange={onUnreadChange} />
  </>;
}
