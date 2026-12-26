import { useState } from 'react';
import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import { ScopeTabs } from '../../shared/ScopeTabs';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { OutputScreen } from './OutputScreen';
import { OutputsScreen } from './OutputsScreen';
import { canSeeOutputs } from './research-access';
import { researchAddress } from './research-address';
import type { ResearchView } from './research-address';
import { emptyOutputsQuery } from './research-query';
import './research.css';

function describeScreen(view: ResearchView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  if (view.area === 'my-research') return { heading: 'Nghiên cứu của tôi', subtitle: 'Công trình bạn kê khai hoặc là đồng tác giả' };
  if (view.id !== null) return { heading: 'Chi tiết công trình', subtitle: 'Minh chứng, tác giả, giờ quy đổi và các bước duyệt' };
  const place = role === 'DepartmentHead' ? departmentName : facultyName;
  return { heading: 'Kê khai nghiên cứu', subtitle: `Công trình của giảng viên ${place ? `thuộc ${place}` : 'trong toàn trường'}` };
}

export function ResearchPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, hasScopeTabs, onOpen }: {
  session: Session;
  view: ResearchView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  hasScopeTabs: boolean;
  onOpen: (view: ResearchView) => void;
}) {
  // Kept here so the filters are still set after a look at one output.
  const [outputsQuery, setOutputsQuery] = useAddressQuery(researchAddress({ area: 'outputs', id: null }), emptyOutputsQuery);
  const [ownQuery, setOwnQuery] = useAddressQuery(researchAddress({ area: 'my-research' }), emptyOutputsQuery);
  const [cameFromOwn, setCameFromOwn] = useState(false);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);
  const list: ResearchView = cameFromOwn || !canSeeOutputs(active) ? { area: 'my-research' } : { area: 'outputs', id: null };

  function open(next: ResearchView) {
    setCameFromOwn(view.area === 'my-research');
    onOpen(next);
  }

  return <WorkspaceFrame
    className="research"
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
        {view.area === 'outputs' && view.id !== null && <AppLink className="workspace-button workspace-back" href={researchAddress(list)} onFollow={() => onOpen(list)}>Về danh sách</AppLink>}
      </div>
      {hasScopeTabs && (view.area === 'my-research' || (view.area === 'outputs' && view.id === null)) && <ScopeTabs label="Nghiên cứu" tabs={[
        { label: 'Kê khai của đơn vị', href: researchAddress({ area: 'outputs', id: null }), isCurrent: view.area === 'outputs', onOpen: () => onOpen({ area: 'outputs', id: null }) },
        { label: 'Nghiên cứu của tôi', href: researchAddress({ area: 'my-research' }), isCurrent: view.area === 'my-research', onOpen: () => onOpen({ area: 'my-research' }) },
      ]} />}
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'my-research' && <OutputsScreen key="own" area="my-research" active={active} query={ownQuery} onQueryChange={setOwnQuery} onOpen={open} />}
      {view.area === 'outputs' && (view.id === null
        ? <OutputsScreen key="all" area="outputs" active={active} query={outputsQuery} onQueryChange={setOutputsQuery} onOpen={open} />
        : <OutputScreen key={view.id} outputId={view.id} onLeft={() => onOpen({ area: 'my-research' })} />)}
    </main>
  </WorkspaceFrame>;
}
