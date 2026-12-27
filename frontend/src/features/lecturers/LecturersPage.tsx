import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { canListLecturers } from './lecturer-access';
import { lecturersAddress } from './lecturer-address';
import { LecturerProfileScreen } from './LecturerProfileScreen';
import { emptyLecturersQuery } from './lecturers-query';
import { LecturersScreen } from './LecturersScreen';
import './lecturers.css';

function describeList({ role, facultyName, departmentName }: Session['activeAssignment']): string {
  if (role === 'DepartmentHead' && departmentName) return `Danh sách giảng viên của Bộ môn ${departmentName}`;
  return `Danh sách giảng viên tại ${facultyName ?? 'Khoa'}`;
}

function describeScreen(session: Session, lecturerId: string | null): { heading: string; subtitle: string } {
  if (lecturerId === null) return { heading: roleLabels.Lecturer, subtitle: describeList(session.activeAssignment) };
  return {
    heading: lecturerId === session.id ? 'Hồ sơ của tôi' : 'Hồ sơ giảng viên',
    subtitle: 'Thông tin chung, hướng nghiên cứu, bằng cấp và chứng chỉ',
  };
}

export function LecturersPage({ session, lecturerId, onOpen }: {
  session: Session;
  /** Null shows the list. */
  lecturerId: string | null;
  onOpen: (lecturerId: string | null) => void;
}) {
  // Kept here so the filters and the page are still set after a look at a profile.
  const [query, setQuery] = useAddressQuery(lecturersAddress, emptyLecturersQuery);
  const { role } = session.activeAssignment;
  const { heading, subtitle } = describeScreen(session, lecturerId);

  return <>
    <div className="workspace-page-heading">
      <div>
        <h1>{heading}</h1>
        <p>{subtitle}</p>
      </div>
      {lecturerId !== null && canListLecturers(role)
        && <AppLink className="workspace-button lecturer-back" href={lecturersAddress} onFollow={() => onOpen(null)}>Về danh sách</AppLink>}
    </div>
    {lecturerId === null
      ? <LecturersScreen session={session} query={query} onQueryChange={setQuery} onOpen={onOpen} />
      : <LecturerProfileScreen key={lecturerId} lecturerId={lecturerId} />}
  </>;
}
