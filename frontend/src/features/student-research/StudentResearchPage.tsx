import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { ConferenceScreen } from './ConferenceScreen';
import { ConferencesScreen } from './ConferencesScreen';
import { ProjectScreen } from './ProjectScreen';
import { ProjectsScreen } from './ProjectsScreen';
import { studentResearchAddress } from './student-research-address';
import type { StudentResearchView } from './student-research-address';
import { emptyConferencesQuery, emptyProjectsQuery } from './student-research-query';
import './student-research.css';

function describeScreen(view: StudentResearchView, facultyName: string | null): { heading: string; subtitle: string } {
  const scope = facultyName ? `thuộc ${facultyName}` : 'trong toàn trường';
  if (view.area === 'conferences') {
    return view.id === null
      ? { heading: 'Hội thảo khoa học', subtitle: `Kế hoạch và kỷ yếu hội thảo ${scope}` }
      : { heading: 'Chi tiết hội thảo', subtitle: 'Thông tin tổ chức, tiến trình duyệt và kỷ yếu hội thảo' };
  }
  return view.id === null
    ? { heading: 'Sinh viên nghiên cứu', subtitle: `Nhóm sinh viên nghiên cứu và tiến độ nghiệm thu ${scope}` }
    : { heading: 'Chi tiết đề tài', subtitle: 'Thông tin đề tài, nhóm sinh viên, báo cáo và biên bản nghiệm thu' };
}

export function StudentResearchPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: StudentResearchView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: StudentResearchView) => void;
}) {
  const [projectsQuery, setProjectsQuery] = useAddressQuery(studentResearchAddress({ area: 'student-projects', id: null }), emptyProjectsQuery);
  const [conferencesQuery, setConferencesQuery] = useAddressQuery(studentResearchAddress({ area: 'conferences', id: null }), emptyConferencesQuery);

  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active.facultyName);
  const backView: StudentResearchView | null = view.id === null ? null : { area: view.area, id: null };

  return <WorkspaceFrame
    className="student-research"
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
        {backView && (
          <AppLink className="workspace-button workspace-back" href={studentResearchAddress(backView)} onFollow={() => onOpen(backView)}>
            Về danh sách
          </AppLink>
        )}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'student-projects' && (view.id === null
        ? <ProjectsScreen active={active} query={projectsQuery} onQueryChange={setProjectsQuery} onOpen={onOpen} />
        : <ProjectScreen key={view.id} projectId={view.id} />)}
      {view.area === 'conferences' && (view.id === null
        ? <ConferencesScreen active={active} query={conferencesQuery} onQueryChange={setConferencesQuery} onOpen={onOpen} />
        : <ConferenceScreen key={view.id} conferenceId={view.id} />)}
    </main>
  </WorkspaceFrame>;
}
