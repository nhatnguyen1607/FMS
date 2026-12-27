import { useAddressQuery } from '../../shared/address-query';
import { ScopeTabs } from '../../shared/ScopeTabs';
import type { Session } from '../../shared/session';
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

export function WorkloadsPage({ session, view, hasScopeTabs, onOpen }: {
  session: Session;
  view: WorkloadsView;
  hasScopeTabs: boolean;
  onOpen: (view: WorkloadsView) => void;
}) {
  const [query, setQuery] = useAddressQuery(workloadsAddress({ area: 'workloads' }), emptyWorkloadsQuery);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);

  return <>
    <div className="workspace-page-heading"><div><h1>{heading}</h1><p>{subtitle}</p></div></div>
    {hasScopeTabs && <ScopeTabs label="Giờ cả năm" tabs={[
      { label: 'Giờ của đơn vị', href: workloadsAddress({ area: 'workloads' }), isCurrent: view.area === 'workloads', onOpen: () => onOpen({ area: 'workloads' }) },
      { label: 'Giờ của tôi', href: workloadsAddress({ area: 'my-workload' }), isCurrent: view.area === 'my-workload', onOpen: () => onOpen({ area: 'my-workload' }) },
    ]} />}
    {view.area === 'faculty-rules' && <RulesScreen />}
    {view.area === 'workloads' && <WorkloadsScreen active={active} query={query} onQueryChange={setQuery} />}
    {view.area === 'my-workload' && <MyWorkloadScreen />}
  </>;
}
