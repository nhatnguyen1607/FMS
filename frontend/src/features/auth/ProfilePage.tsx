import type { ReactNode } from 'react';
import { Icon } from '../../shared/Icons';
import { roleLabels } from '../../shared/roles';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { portfolioLabels } from './auth-api';
import type { Session } from './auth-api';
import './profile.css';

export function ProfilePage({ session, onExit, exitDisabled, sessionError, accountControls }: {
  session: Session;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
}) {
  const assignment = session.activeAssignment;
  const facultyLabel = assignment.facultyName ?? 'Toàn trường';

  return <WorkspaceFrame
    navigationLabel="Cá nhân"
    navigation={<button type="button" aria-current="page"><Icon name="person" size={19} />Thông tin tài khoản</button>}
    context={<WorkspaceBreadcrumb area={facultyLabel} current="Thông tin tài khoản" />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[assignment.role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>Thông tin tài khoản</h1>
          <p>{facultyLabel}</p>
        </div>
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      <section className="workspace-panel profile-panel" aria-label="Thông tin tài khoản">
        <dl className="profile-details">
          <div><dt>Họ và tên</dt><dd>{session.name}</dd></div>
          {session.email && <div><dt>Email</dt><dd>{session.email}</dd></div>}
          <div><dt>Vai trò</dt><dd>{roleLabels[assignment.role]}</dd></div>
          <div><dt>Khoa</dt><dd>{facultyLabel}</dd></div>
          {assignment.departmentName && <div><dt>Bộ môn</dt><dd>{assignment.departmentName}</dd></div>}
          {assignment.portfolio && <div><dt>Mảng phụ trách</dt><dd>{portfolioLabels[assignment.portfolio]}</dd></div>}
        </dl>
      </section>
    </main>
  </WorkspaceFrame>;
}
