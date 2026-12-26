import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { CoursesScreen } from './CoursesScreen';
import { MyTeachingScreen } from './MyTeachingScreen';
import { emptyPlansQuery } from './plans-query';
import { PlanScreen } from './PlanScreen';
import { PlansScreen } from './PlansScreen';
import { plansAddress } from './teaching-address';
import type { TeachingView } from './teaching-address';
import './teaching.css';

function describeScreen(view: TeachingView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  const place = role === 'DepartmentHead' ? departmentName : facultyName;
  if (view.area === 'courses') return { heading: 'Học phần', subtitle: `Học phần ${place ? `của ${place}` : 'trong toàn trường'}, theo dữ liệu của Phòng Đào tạo` };
  if (view.area === 'my-teaching') return { heading: 'Lịch dạy của tôi', subtitle: 'Các lớp bạn được phân công theo từng học kỳ' };
  if (view.planId !== null) return { heading: 'Bản phân công', subtitle: 'Lớp học phần, giảng viên và cảnh báo của một Bộ môn' };
  return { heading: 'Phân công giảng dạy', subtitle: `Bản phân công theo học kỳ ${place ? `của ${place}` : 'trong toàn trường'}` };
}

export function TeachingPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: TeachingView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: TeachingView) => void;
}) {
  // Kept here so the filters are still set after a look at a plan.
  const [plansQuery, setPlansQuery] = useAddressQuery(plansAddress, emptyPlansQuery);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);

  return <WorkspaceFrame
    className="teaching"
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
        {view.area === 'plans' && view.planId !== null
          && <AppLink className="workspace-button workspace-back" href={plansAddress} onFollow={() => onOpen({ area: 'plans', planId: null })}>Về danh sách</AppLink>}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'courses' && <CoursesScreen active={active} />}
      {view.area === 'my-teaching' && <MyTeachingScreen />}
      {view.area === 'plans' && (view.planId === null
        ? <PlansScreen active={active} query={plansQuery} onQueryChange={setPlansQuery} onOpen={planId => onOpen({ area: 'plans', planId })} />
        : <PlanScreen key={view.planId} planId={view.planId} role={active.role} />)}
    </main>
  </WorkspaceFrame>;
}
