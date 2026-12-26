import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { curriculumAddress } from './curriculum-address';
import type { CurriculumView } from './curriculum-address';
import { ProgramScreen } from './ProgramScreen';
import { ProgramsScreen } from './ProgramsScreen';
import { SyllabusesScreen } from './SyllabusesScreen';
import { SyllabusScreen } from './SyllabusScreen';
import { emptySyllabusesQuery } from './syllabuses-query';
import './curriculum.css';

function describeScreen({ area, id }: CurriculumView, { role, facultyName, departmentName }: Session['activeAssignment']): { heading: string; subtitle: string } {
  const place = facultyName ? `của ${facultyName}` : 'trong toàn trường';
  if (area === 'programs') {
    return { heading: 'Chương trình đào tạo', subtitle: id === null ? `Chương trình ${place}, theo dữ liệu của Phòng Đào tạo` : 'Chuẩn đầu ra và học phần, theo dữ liệu của Phòng Đào tạo' };
  }
  if (id !== null) return { heading: 'Đề cương học phần', subtitle: 'Các phiên bản, chuẩn đầu ra và ma trận CLO – PLO' };
  if (role === 'Lecturer') return { heading: 'Đề cương học phần', subtitle: 'Đề cương của các học phần bạn dạy theo phân công đã duyệt' };
  return { heading: 'Đề cương học phần', subtitle: `Đề cương của các học phần ${role === 'DepartmentHead' ? `thuộc ${departmentName}` : place}` };
}

export function CurriculumPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: CurriculumView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: CurriculumView) => void;
}) {
  // Kept here so the filters are still set after a look at one course.
  const [query, setQuery] = useAddressQuery(curriculumAddress({ area: 'syllabuses', id: null }), emptySyllabusesQuery);
  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active);
  const list: CurriculumView = { area: view.area, id: null };

  return <WorkspaceFrame
    className="curriculum"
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
        {view.id !== null && <AppLink className="workspace-button workspace-back" href={curriculumAddress(list)} onFollow={() => onOpen(list)}>Về danh sách</AppLink>}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'programs' && (view.id === null
        ? <ProgramsScreen showFaculty={active.role === 'Admin'} onOpen={onOpen} />
        : <ProgramScreen key={view.id} programId={view.id} />)}
      {view.area === 'syllabuses' && (view.id === null
        ? <SyllabusesScreen active={active} query={query} onQueryChange={setQuery} onOpen={onOpen} />
        : <SyllabusScreen key={view.id} courseId={view.id} />)}
    </main>
  </WorkspaceFrame>;
}
