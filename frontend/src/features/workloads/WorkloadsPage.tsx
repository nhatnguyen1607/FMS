import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { roleLabels } from '../../shared/roles';
import { ScopeTabs } from '../../shared/ScopeTabs';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { MyWorkloadScreen } from './MyWorkloadScreen';
import { RulesScreen } from './RulesScreen';
import { emptyWorkloadsQuery } from './workloads-api';
import { workloadsAddress } from './workloads-address';
import type { WorkloadsView } from './workloads-address';
import { WorkloadsScreen } from './WorkloadsScreen';
import './workloads.css';

function describeScreen({ area }: WorkloadsView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  if (area === 'my-workload') return { heading: 'Giờ của tôi', subtitle: 'Giờ dạy, khóa luận và nghiên cứu của bạn trong một năm học' };
  if (area === 'faculty-rules') return { heading: 'Hệ số và định mức', subtitle: 'Giáo vụ Khoa nhập, Trưởng khoa duyệt. Số chưa duyệt không được dùng để tính.' };
  return role === 'DepartmentHead'
    ? { heading: 'Giờ cả năm', subtitle: `Giờ dạy còn thiếu của giảng viên thuộc ${departmentName}` }
    : { heading: 'Giờ cả năm', subtitle: `Giờ dạy, khóa luận và nghiên cứu của giảng viên thuộc ${facultyName}` };
}

export function WorkloadsPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, hasScopeTabs, onOpen }: {
  session: Session;
  view: WorkloadsView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  hasScopeTabs: boolean;
  onOpen: (view: WorkloadsView) => void;
}) {
  const [query, setQuery] = useAddressQuery(workloadsAddress({ area: 'workloads' }), emptyWorkloadsQuery);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);

  return <WorkspaceFrame
    className="workloads"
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
      <div className="workspace-page-heading"><div><h1>{heading}</h1><p>{subtitle}</p></div></div>
      {hasScopeTabs && <ScopeTabs label="Giờ cả năm" tabs={[
        { label: 'Giờ của đơn vị', href: workloadsAddress({ area: 'workloads' }), isCurrent: view.area === 'workloads', onOpen: () => onOpen({ area: 'workloads' }) },
        { label: 'Giờ của tôi', href: workloadsAddress({ area: 'my-workload' }), isCurrent: view.area === 'my-workload', onOpen: () => onOpen({ area: 'my-workload' }) },
      ]} />}
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'faculty-rules' && <RulesScreen active={active} />}
      {view.area === 'workloads' && <WorkloadsScreen active={active} query={query} onQueryChange={setQuery} />}
      {view.area === 'my-workload' && <MyWorkloadScreen />}
    </main>
  </WorkspaceFrame>;
}
