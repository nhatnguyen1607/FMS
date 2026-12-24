import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import { compareRoles, roleLabels } from '../../shared/roles';
import { StatusBadge } from '../../shared/StatusBadge';
import { userInitials } from '../../shared/user-initials';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { formatAssignmentScope, getProfile, portfolioLabels } from './auth-api';
import type { Session, UserProfile } from './auth-api';
import { formatProfileDate, resolveProfileWorkplace, roleBadgeTone } from './profile-utils';
import './profile.css';

function FactValue({ value, tabular = false }: { value: string | null; tabular?: boolean }) {
  if (!value) return <dd className="is-empty">Chưa cập nhật</dd>;
  return <dd className={tabular ? 'workspace-tabular' : undefined}>{value}</dd>;
}

export function ProfilePage({ session, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls }: {
  session: Session;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
}) {
  const [retryCount, setRetryCount] = useState(0);
  const [state, setState] = useState<{ key: string; profile: UserProfile | null; error: string }>({
    key: '',
    profile: null,
    error: '',
  });
  const grants = session.assignments.map(item => item.id).join();
  const requestKey = `${session.id}:${grants}:${retryCount}`;

  useEffect(() => {
    const controller = new AbortController();
    getProfile(controller.signal)
      .then(profile => {
        if (controller.signal.aborted) return;
        setState({ key: requestKey, profile, error: '' });
      })
      .catch(reason => {
        if (controller.signal.aborted) return;
        const message = reason instanceof Error ? reason.message : 'Không thể tải thông tin tài khoản.';
        setState({ key: requestKey, profile: null, error: message });
      });
    return () => controller.abort();
  }, [requestKey]);

  const activeAssignment = session.activeAssignment;
  const facultyLabel = activeAssignment.facultyName ?? 'Toàn trường';
  const loading = state.key !== requestKey;
  const profile = state.key === requestKey ? state.profile : null;
  const loadError = state.key === requestKey ? state.error : '';
  const workplace = profile ? resolveProfileWorkplace(profile, activeAssignment) : null;
  const sortedAssignments = profile
    ? [...profile.assignments].sort((a, b) => compareRoles(a.role, b.role))
    : [];

  return <WorkspaceFrame
    className="profile-page"
    navigationLabel={navigationLabel}
    navigation={navigation}
    context={<WorkspaceBreadcrumb area={facultyLabel} current="Thông tin tài khoản" />}
    account={<>
      {accountControls}
      <WorkspaceUser name={session.name} role={roleLabels[activeAssignment.role]} />
    </>}
    onExit={onExit}
    exitDisabled={exitDisabled}>
    <main className="workspace-main" id="main-content" tabIndex={-1}>
      <div className="workspace-page-heading">
        <div>
          <h1>Thông tin tài khoản</h1>
          <p>Hồ sơ cá nhân, nơi làm việc và các vai trò được cấp trong hệ thống</p>
        </div>
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {loading && <div className="workspace-panel profile-loading" role="status" aria-busy="true">
        Đang tải thông tin tài khoản…
      </div>}
      {!loading && loadError && <div className="workspace-load-error" role="alert">
        <span>{loadError}</span>
        <button className="workspace-button" type="button" onClick={() => setRetryCount(count => count + 1)}>Thử lại</button>
      </div>}
      {!loading && profile && workplace && <div className="profile-layout">
        <section className="workspace-panel profile-head" aria-label="Tóm tắt tài khoản">
          <span className="profile-avatar" aria-hidden="true">{userInitials(profile.name)}</span>
          <div className="profile-head-body">
            <h2 className="profile-name">{profile.name}</h2>
            <div className="profile-head-meta">
              <StatusBadge tone={roleBadgeTone(activeAssignment.role)}>{roleLabels[activeAssignment.role]}</StatusBadge>
              <span className="profile-scope">{formatAssignmentScope(activeAssignment)}</span>
            </div>
          </div>
        </section>

        <div className="profile-sections">
          <section className="workspace-panel profile-section" aria-labelledby="profile-personal-heading">
            <h2 id="profile-personal-heading">Thông tin cá nhân</h2>
            <dl className="profile-facts">
              <div><dt>Họ và tên</dt><FactValue value={profile.name} /></div>
              <div><dt>Email</dt><FactValue value={profile.email} /></div>
              <div><dt>Mã cán bộ</dt><FactValue value={profile.staffCode} /></div>
            </dl>
          </section>

          <section className="workspace-panel profile-section" aria-labelledby="profile-workplace-heading">
            <h2 id="profile-workplace-heading">Nơi làm việc</h2>
            <dl className="profile-facts">
              <div><dt>Khoa</dt><FactValue value={workplace.faculty} /></div>
              <div><dt>Bộ môn</dt><FactValue value={workplace.department} /></div>
            </dl>
          </section>

          <section className="workspace-panel profile-section" aria-labelledby="profile-signin-heading">
            <h2 id="profile-signin-heading">Đăng nhập</h2>
            <dl className="profile-facts">
              <div>
                <dt>Google</dt>
                <dd>
                  <StatusBadge tone={profile.googleLinked ? 'success' : 'neutral'}>
                    {profile.googleLinked ? 'Đã liên kết' : 'Chưa liên kết'}
                  </StatusBadge>
                </dd>
              </div>
              <div><dt>Tham gia FMS từ</dt><FactValue value={formatProfileDate(profile.createdAt)} tabular /></div>
            </dl>
          </section>
        </div>

        <section className="workspace-panel profile-assignments" aria-labelledby="profile-roles-heading">
          <div className="workspace-panel-header">
            <h2 id="profile-roles-heading">Vai trò được cấp <span className="workspace-count">{sortedAssignments.length}</span></h2>
          </div>
          {sortedAssignments.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng vai trò được cấp">
            <table className="workspace-table profile-assignments-table">
              <thead><tr>
                <th scope="col">Vai trò</th>
                <th scope="col">Khoa</th>
                <th scope="col">Bộ môn / Mảng phụ trách</th>
                <th scope="col">Ngày cấp</th>
                <th scope="col">Người cấp</th>
              </tr></thead>
              <tbody>{sortedAssignments.map(item => {
                const isCurrent = item.id === activeAssignment.id;
                const facultyText = item.role === 'Admin' ? 'Toàn trường' : item.facultyName;
                const grantedDate = formatProfileDate(item.grantedAt);
                return <tr key={item.id}>
                  <td data-label="Vai trò">
                    <div className="profile-role-badges">
                      <StatusBadge tone={roleBadgeTone(item.role)}>{roleLabels[item.role]}</StatusBadge>
                      {isCurrent && <StatusBadge tone="success">Đang dùng</StatusBadge>}
                    </div>
                  </td>
                  <td data-label="Khoa">{facultyText ?? <span className="workspace-muted">—</span>}</td>
                  <td data-label="Bộ môn / Mảng">
                    {item.departmentName
                      ?? (item.portfolio
                        ? <span className={item.portfolio === 'research' ? 'profile-research' : undefined}>{portfolioLabels[item.portfolio]}</span>
                        : <span className="workspace-muted">—</span>)}
                  </td>
                  <td className="workspace-tabular" data-label="Ngày cấp">{grantedDate ?? <span className="workspace-muted">—</span>}</td>
                  <td data-label="Người cấp">{item.grantedBy ?? 'Hệ thống'}</td>
                </tr>;
              })}</tbody>
            </table>
          </div> : <p className="profile-empty">Tài khoản chưa được cấp vai trò nào. Hãy liên hệ Trưởng khoa hoặc Admin IT để được cấp quyền.</p>}
        </section>
      </div>}
    </main>
  </WorkspaceFrame>;
}
