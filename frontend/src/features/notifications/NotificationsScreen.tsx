import { useCallback } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { AppLink } from '../../shared/AppLink';
import { changeFilters } from '../../shared/list-query';
import { FilterBar } from '../../shared/ListFilters';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { useAction } from '../../shared/use-action';
import { useLastPage } from '../../shared/use-list-controls';
import { describeNotification, goneRecordText, switchScopeText } from './notification-text';
import { markNotificationRead } from './notifications-api';
import type { NotificationItem, NotificationPage, NotificationTarget } from './notifications-api';
import { emptyNotificationsQuery, notificationsPath } from './notifications-query';
import type { NotificationState, NotificationsQuery } from './notifications-query';

const noun = 'thông báo';

export function NotificationsScreen({ query, onQueryChange, resolveTarget, onUnreadChange }: {
  query: NotificationsQuery;
  onQueryChange: Dispatch<SetStateAction<NotificationsQuery>>;
  resolveTarget: (item: Pick<NotificationItem, 'recordType' | 'openId' | 'recordName'>) => NotificationTarget;
  onUnreadChange: () => void;
}) {
  const notifications = useServerData<NotificationPage>(notificationsPath(query));
  const action = useAction();
  const busy = action.busy || notifications.loading;

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((state: NotificationState) => onQueryChange(old => changeFilters(old, { state })), [onQueryChange]);
  useLastPage(notifications, query.page, showPage);

  function markAllRead() {
    void action.run({
      path: '/notifications/read-all',
      method: 'POST',
      success: 'Đã đánh dấu tất cả thông báo là đã đọc.',
      onSuccess: () => {
        notifications.reload();
        onUnreadChange();
      },
    });
  }

  function markOneRead(id: string) {
    void action.run({
      path: `/notifications/${id}/read`,
      method: 'POST',
      success: 'Đã đánh dấu thông báo là đã đọc.',
      onSuccess: () => {
        notifications.reload();
        onUnreadChange();
      },
    });
  }

  /** The record opens at once: a slow answer must not move the person away from a later page. A failed request leaves the message unread. */
  function openItem(item: NotificationItem, open: () => void) {
    if (item.readAt === null) void markNotificationRead(item.id).then(onUnreadChange, () => {});
    open();
  }

  const data = notifications.data;
  const filtered = query.state === 'unread';

  return <>
    <ScreenMessages action={action} sources={[notifications]} />
    <div className="notifications-toolbar">
      <FilterBar label="Bộ lọc thông báo" total={data?.total} noun={noun} active={filtered} onClear={() => onQueryChange(emptyNotificationsQuery)}>
        <label>Trạng thái
          <select value={query.state} onChange={event => change(event.target.value as NotificationState)}>
            <option value="">Tất cả</option>
            <option value="unread">Chưa đọc</option>
          </select>
        </label>
      </FilterBar>
    </div>
    {data && data.unread > 0 && <div className="workspace-actions">
      <button className="workspace-button" type="button" disabled={busy} onClick={markAllRead}>Đánh dấu đã đọc tất cả</button>
    </div>}
    {data ? <section className="workspace-panel" aria-label="Danh sách thông báo" aria-busy={notifications.loading}>
      {data.items.length > 0 ? <>
        <ul className="notification-list">
          {data.items.map(item => {
            const unread = item.readAt === null;
            const target = resolveTarget(item);
            return <li key={item.id} className={`notification-item${unread ? ' is-unread' : ''}`}>
              <div className="notification-body">
                <p className="notification-text">{describeNotification(item.kind)}</p>
                <div className="notification-meta">
                  {target.kind === 'open'
                    ? <AppLink className="record-link" href={target.href} onFollow={() => openItem(item, target.open)}>{item.recordName}</AppLink>
                    : <span className={item.recordName === null ? 'workspace-muted' : 'notification-record'}>{item.recordName ?? goneRecordText}</span>}
                  <time className="workspace-tabular" dateTime={item.createdAt}>{formatTime(item.createdAt)}</time>
                  {target.kind === 'switch-scope' && <span>{switchScopeText}</span>}
                </div>
              </div>
              <div className="notification-actions">
                {unread && <>
                  <StatusBadge tone="info">Chưa đọc</StatusBadge>
                  <button className="workspace-button workspace-quiet" type="button" disabled={busy}
                    aria-label={`Đánh dấu đã đọc: ${describeNotification(item.kind)} ${item.recordName ?? ''}`.trim()} onClick={() => markOneRead(item.id)}>
                    Đánh dấu đã đọc
                  </button>
                </>}
              </div>
            </li>;
          })}
        </ul>
        <Pager data={data} page={query.page} noun={noun} onPageChange={showPage} />
      </> : <p className="workspace-empty">{filtered ? 'Bạn không có thông báo chưa đọc.' : 'Chưa có thông báo nào.'}</p>}
    </section> : notifications.error === '' && <LoadingPanel />}
  </>;
}
