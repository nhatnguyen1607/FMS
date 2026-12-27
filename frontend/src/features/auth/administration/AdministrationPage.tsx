import type { ReactNode } from 'react';
import { useAddressQuery } from '../../../shared/address-query';
import { roleLabels } from '../../../shared/roles';
import type { Session } from '../../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../../shared/WorkspaceFrame';
import { DepartmentsScreen } from './DepartmentsScreen';
import { FacultiesScreen } from './FacultiesScreen';
import { emptyPeopleQuery } from './people-query';
import { PeopleScreen } from './PeopleScreen';
import { SchoolDataScreen } from './SchoolDataScreen';
import './administration.css';

export type AdminTab = 'faculties' | 'departments' | 'school-data' | 'people';

function describeTab(tab: AdminTab, session: Session): { name: string; heading: string; subtitle: string } {
  const facultyName = session.activeAssignment.role === 'Admin' ? null : (session.activeAssignment.facultyName ?? 'Khoa');
  if (tab === 'faculties') {
    return { name: 'Khoa', heading: 'Khoa', subtitle: 'Các Khoa trực thuộc VKU, theo dữ liệu của nhà trường' };
  }
  if (tab === 'departments') {
    return {
      name: 'Bộ môn',
      heading: 'Bộ môn',
      subtitle: `Các Bộ môn ${facultyName ? `thuộc ${facultyName}` : 'trong từng Khoa'}, theo dữ liệu của nhà trường`,
    };
  }
  if (tab === 'school-data') {
    return { name: 'Dữ liệu các phòng', heading: 'Dữ liệu các phòng', subtitle: 'Nạp lại dữ liệu do các phòng của trường gửi và xem kết quả từng lần' };
  }
  return {
    name: 'Người dùng và quyền',
    heading: 'Người dùng và quyền',
    subtitle: facultyName ? `Danh sách tài khoản và vai trò tại ${facultyName}` : 'Danh sách tài khoản và phân quyền trên toàn trường',
  };
}

export function AdministrationPage({ session, tab, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpenTab, onOwnRightsChange }: {
  session: Session;
  tab: AdminTab;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpenTab: (tab: AdminTab) => void;
  onOwnRightsChange: () => Promise<void>;
}) {
  // Kept in the address so reload, back, forward and other tabs keep the filters.
  const [peopleQuery, setPeopleQuery] = useAddressQuery('/administration', emptyPeopleQuery, { current: tab, target: 'people' });
  const { role, facultyName } = session.activeAssignment;
  const { name, heading, subtitle } = describeTab(tab, session);

  function showMissingPeople() {
    setPeopleQuery({ ...emptyPeopleQuery, status: 'MISSING' });
    onOpenTab('people');
  }

  return <WorkspaceFrame
    className="administration"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={role === 'Admin' ? 'Quản trị toàn trường' : (facultyName ?? 'Toàn trường')} current={name} />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>{heading}</h1>
          <p>{subtitle}</p>
        </div>
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {tab === 'faculties' && <FacultiesScreen />}
      {tab === 'departments' && <DepartmentsScreen session={session} />}
      {tab === 'school-data' && <SchoolDataScreen onShowMissingPeople={showMissingPeople} />}
      {tab === 'people' && <PeopleScreen session={session} query={peopleQuery} onQueryChange={setPeopleQuery} onOwnRightsChange={onOwnRightsChange} />}
    </main>
  </WorkspaceFrame>;
}
