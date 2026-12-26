import { useState } from 'react';
import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import { ScopeTabs } from '../../shared/ScopeTabs';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { DelegationsScreen } from './DelegationsScreen';
import { canSeeRequests } from './eoffice-access';
import { eofficeAddress } from './eoffice-address';
import type { EOfficeView } from './eoffice-address';
import { emptyRequestsQuery } from './eoffice-query';
import { RequestScreen } from './RequestScreen';
import { RequestsScreen } from './RequestsScreen';
import './eoffice.css';

function describeScreen(view: EOfficeView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  if (view.area === 'my-requests') return { heading: 'Đơn của tôi', subtitle: 'Đơn hành chính bạn đã tạo hoặc đang gửi duyệt' };
  if (view.area === 'delegations') return { heading: 'Ủy quyền', subtitle: `Giao việc duyệt của ${roleLabels.Dean} cho ${roleLabels.ViceDean} trong một thời gian` };
  if (view.id !== null) return { heading: 'Chi tiết đơn từ', subtitle: 'Thông tin, tệp đính kèm và trình tự duyệt' };
  const place = role === 'DepartmentHead' ? departmentName : facultyName;
  return { heading: 'Đơn từ', subtitle: `Đơn hành chính ${place ? `thuộc ${place}` : 'trong toàn trường'}` };
}

export function EOfficePage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, hasScopeTabs, onOpen }: {
  session: Session;
  view: EOfficeView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  hasScopeTabs: boolean;
  onOpen: (view: EOfficeView) => void;
}) {
  const [requestsQuery, setRequestsQuery] = useAddressQuery(eofficeAddress({ area: 'requests', id: null }), emptyRequestsQuery);
  const [ownQuery, setOwnQuery] = useAddressQuery(eofficeAddress({ area: 'my-requests' }), emptyRequestsQuery);
  const [cameFromOwn, setCameFromOwn] = useState(false);

  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);
  const listView: EOfficeView = cameFromOwn || !canSeeRequests(active) ? { area: 'my-requests' } : { area: 'requests', id: null };

  function open(next: EOfficeView) {
    setCameFromOwn(view.area === 'my-requests');
    onOpen(next);
  }

  return <WorkspaceFrame
    className="eoffice"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={active.facultyName ?? 'Toàn trường'} current={heading} />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[active.role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>{heading}</h1>
          <p>{subtitle}</p>
        </div>
        {view.area === 'requests' && view.id !== null && (
          <AppLink className="workspace-button workspace-back" href={eofficeAddress(listView)} onFollow={() => onOpen(listView)}>
            Về danh sách
          </AppLink>
        )}
      </div>
      {hasScopeTabs && (view.area === 'my-requests' || (view.area === 'requests' && view.id === null)) && <ScopeTabs label="Đơn từ" tabs={[
        { label: 'Đơn từ của đơn vị', href: eofficeAddress({ area: 'requests', id: null }), isCurrent: view.area === 'requests', onOpen: () => onOpen({ area: 'requests', id: null }) },
        { label: 'Đơn của tôi', href: eofficeAddress({ area: 'my-requests' }), isCurrent: view.area === 'my-requests', onOpen: () => onOpen({ area: 'my-requests' }) },
      ]} />}
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'my-requests' && (
        <RequestsScreen
          key="own"
          area="my-requests"
          active={active}
          assignments={session.assignments}
          query={ownQuery}
          onQueryChange={setOwnQuery}
          onOpen={open} />
      )}
      {view.area === 'requests' && (view.id === null
        ? <RequestsScreen
          key="all"
          area="requests"
          active={active}
          assignments={session.assignments}
          query={requestsQuery}
          onQueryChange={setRequestsQuery}
          onOpen={open} />
        : <RequestScreen
          key={view.id}
          requestId={view.id}
          personId={session.id}
          active={active}
          assignments={session.assignments}
          onOpen={onOpen} />)}
      {view.area === 'delegations' && <DelegationsScreen />}
    </main>
  </WorkspaceFrame>;
}
