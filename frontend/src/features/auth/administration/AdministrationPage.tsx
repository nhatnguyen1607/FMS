import { useAddressQuery } from '../../../shared/address-query';
import type { Session } from '../../../shared/session';
import { DepartmentsScreen } from './DepartmentsScreen';
import { FacultiesScreen } from './FacultiesScreen';
import { emptyPeopleQuery } from './people-query';
import { PeopleScreen } from './PeopleScreen';
import { SchoolDataScreen } from './SchoolDataScreen';
import './administration.css';

export type AdminTab = 'faculties' | 'departments' | 'school-data' | 'people';

function describeTab(tab: AdminTab, session: Session): { heading: string; subtitle: string } {
  const facultyName = session.activeAssignment.role === 'Admin' ? null : (session.activeAssignment.facultyName ?? 'Khoa');
  if (tab === 'faculties') {
    return { heading: 'Khoa', subtitle: 'Các Khoa trực thuộc VKU, theo dữ liệu của nhà trường' };
  }
  if (tab === 'departments') {
    return {
      heading: 'Bộ môn',
      subtitle: `Các Bộ môn ${facultyName ? `thuộc ${facultyName}` : 'trong từng Khoa'}, theo dữ liệu của nhà trường`,
    };
  }
  if (tab === 'school-data') {
    return { heading: 'Dữ liệu các phòng', subtitle: 'Nạp lại dữ liệu do các phòng của trường gửi và xem kết quả từng lần' };
  }
  return {
    heading: 'Người dùng và quyền',
    subtitle: facultyName ? `Danh sách tài khoản và vai trò tại ${facultyName}` : 'Danh sách tài khoản và phân quyền trên toàn trường',
  };
}

export function AdministrationPage({ session, tab, onOpenTab, onOwnRightsChange }: {
  session: Session;
  tab: AdminTab;
  onOpenTab: (tab: AdminTab) => void;
  onOwnRightsChange: () => Promise<void>;
}) {
  // Kept in the address so reload, back, forward and other tabs keep the filters.
  const [peopleQuery, setPeopleQuery] = useAddressQuery('/administration', emptyPeopleQuery, { current: tab, target: 'people' });
  const { heading, subtitle } = describeTab(tab, session);

  function showMissingPeople() {
    setPeopleQuery({ ...emptyPeopleQuery, status: 'MISSING' });
    onOpenTab('people');
  }

  return <>
    <div className="workspace-page-heading">
      <div>
        <h1>{heading}</h1>
        <p>{subtitle}</p>
      </div>
    </div>
    {tab === 'faculties' && <FacultiesScreen />}
    {tab === 'departments' && <DepartmentsScreen session={session} />}
    {tab === 'school-data' && <SchoolDataScreen onShowMissingPeople={showMissingPeople} />}
    {tab === 'people' && <PeopleScreen session={session} query={peopleQuery} onQueryChange={setPeopleQuery} onOwnRightsChange={onOwnRightsChange} />}
  </>;
}
