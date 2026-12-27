import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { historyAddress } from './history-address';
import { emptyHistoryQuery } from './history-query';
import { HistoryScreen } from './HistoryScreen';
import './history.css';

export function HistoryPage({ session, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls }: {
  session: Session;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
}) {
  const [query, setQuery] = useAddressQuery(historyAddress, emptyHistoryQuery);
  const { role } = session.activeAssignment;

  return <WorkspaceFrame
    className="history"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area="Quản trị toàn trường" current="Lịch sử thao tác" />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>Lịch sử thao tác</h1>
          <p>Nhật ký các thay đổi dữ liệu và phân quyền trong hệ thống</p>
        </div>
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      <HistoryScreen query={query} onQueryChange={setQuery} />
    </main>
  </WorkspaceFrame>;
}
