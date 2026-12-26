import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { notificationsAddress } from './notifications-address';
import type { NotificationItem, NotificationTarget } from './notifications-api';
import { emptyNotificationsQuery } from './notifications-query';
import { NotificationsScreen } from './NotificationsScreen';
import './notifications.css';

export function NotificationsPage({ session, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, resolveTarget, onUnreadChange }: {
  session: Session;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  resolveTarget: (item: Pick<NotificationItem, 'recordType' | 'openId' | 'recordName'>) => NotificationTarget;
  onUnreadChange: () => void;
}) {
  const [query, setQuery] = useAddressQuery(notificationsAddress, emptyNotificationsQuery);
  const active = session.activeAssignment;

  return <WorkspaceFrame
    className="notifications"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={active.facultyName ?? 'Toàn trường'} current="Thông báo" />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[active.role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>Thông báo</h1>
          <p>Cập nhật về phân công giảng dạy, khóa luận, nghiên cứu, đề cương, giờ chuẩn, đơn từ, phòng Lab và cố vấn học tập</p>
        </div>
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      <NotificationsScreen query={query} onQueryChange={setQuery} resolveTarget={resolveTarget} onUnreadChange={onUnreadChange} />
    </main>
  </WorkspaceFrame>;
}
