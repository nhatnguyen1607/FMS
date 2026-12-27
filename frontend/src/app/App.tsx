import { Suspense, useCallback, useEffect, useRef, useState } from 'react';
import { changeScope, getAuthOptions, getSession, logout, signInSample, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions } from '../features/auth/auth-api';
import { LoginPage } from '../features/auth/LoginPage';
import type { DashboardRequestDialogProps } from '../features/dashboard/DashboardPage';
import { NotificationBell } from '../features/notifications/NotificationBell';
import { getUnreadCount } from '../features/notifications/notifications-api';
import type { NotificationItem, NotificationTarget } from '../features/notifications/notifications-api';
import { isSamePath } from '../shared/address-query';
import { Dialog } from '../shared/Dialogs';
import { Icon } from '../shared/Icons';
import { compareRoles, roleLabels } from '../shared/roles';
import { LoadingPanel } from '../shared/ScreenMessages';
import { formatAssignmentScope } from '../shared/session';
import type { Session } from '../shared/session';
import { onExpiredSession, rememberAssignment, rememberReturnAddress, takeReturnAddress } from '../shared/tab-session';
import { confirmLeaving } from '../shared/unsaved-changes';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceNavGroup, WorkspaceUser } from '../shared/WorkspaceFrame';
import { addressOf, hasScopeTabs, isShownBy, keepsAddressFilters, landing, menuFor, readView, resolveAdminTab, resolveNotificationLink, resolveView, screenOf, viewOf } from './navigation';
import type { RequestedView, Screen, View } from './navigation';
import { describeFrame, describeView } from './page-frame';
import { acceptMove, isAtCurrentPosition, pushPage, replacePage, startPageHistory, undoMove } from './page-history';
import { lazyPage, PageBoundary, pageLoadErrorMessage } from './PageBoundary';
import { SessionExpiredDialog } from './SessionExpiredDialog';

const AdvisingPage = lazyPage(() => import('../features/advising/AdvisingPage'), 'AdvisingPage');
const AdministrationPage = lazyPage(() => import('../features/auth/administration/AdministrationPage'), 'AdministrationPage');
const ProfilePage = lazyPage(() => import('../features/auth/ProfilePage'), 'ProfilePage');
const CurriculumPage = lazyPage(() => import('../features/curriculum/CurriculumPage'), 'CurriculumPage');
const DashboardPage = lazyPage(() => import('../features/dashboard/DashboardPage'), 'DashboardPage');
const EOfficePage = lazyPage(() => import('../features/eoffice/EOfficePage'), 'EOfficePage');
const LazyRequestReviewDialog = lazyPage(() => import('../features/eoffice/RequestReviewDialog'), 'RequestReviewDialog');
const HistoryPage = lazyPage(() => import('../features/history/HistoryPage'), 'HistoryPage');
const LabsPage = lazyPage(() => import('../features/labs/LabsPage'), 'LabsPage');
const LecturersPage = lazyPage(() => import('../features/lecturers/LecturersPage'), 'LecturersPage');
const NotificationsPage = lazyPage(() => import('../features/notifications/NotificationsPage'), 'NotificationsPage');
const ResearchPage = lazyPage(() => import('../features/research/ResearchPage'), 'ResearchPage');
const StudentResearchPage = lazyPage(() => import('../features/student-research/StudentResearchPage'), 'StudentResearchPage');
const TeachingPage = lazyPage(() => import('../features/teaching/TeachingPage'), 'TeachingPage');
const ThesesPage = lazyPage(() => import('../features/theses/ThesesPage'), 'ThesesPage');
const WorkloadsPage = lazyPage(() => import('../features/workloads/WorkloadsPage'), 'WorkloadsPage');

function DashboardRequestDialog(props: DashboardRequestDialogProps) {
  return <PageBoundary
    resetKey={props.requestId}
    renderError={reload => <Dialog heading="Xem và duyệt đơn" canLeave={() => true} onClose={props.onClose}>
      <p className="workspace-load-error" role="alert">{pageLoadErrorMessage}</p>
      <div className="workspace-inline">
        <button className="workspace-button workspace-primary" type="button" onClick={reload}>Tải lại trang</button>
        <button className="workspace-button" type="button" onClick={props.onClose}>Đóng</button>
      </div>
    </Dialog>}>
    <Suspense fallback={<Dialog heading="Xem và duyệt đơn" canLeave={() => true} onClose={props.onClose}>
      <p className="workspace-muted" role="status">Đang tải dữ liệu…</p>
      <div className="workspace-inline">
        <button className="workspace-button" type="button" onClick={props.onClose}>Đóng</button>
      </div>
    </Dialog>}>
      <LazyRequestReviewDialog {...props} />
    </Suspense>
  </PageBoundary>;
}

const portalUrl = 'https://daotao.vku.udn.vn/';
const ssoErrors = {
  sso: 'Không thể xác thực tài khoản Google VKU. Hãy kiểm tra tài khoản hoặc thử lại.',
  unavailable: 'Google SSO chưa được cấu hình cho FMS.',
  access: 'Tài khoản đã được ghi nhận nhưng chưa có quyền. Hãy liên hệ Admin IT để được cấp quyền.',
  blocked: 'Tài khoản đã bị khóa. Hãy liên hệ Admin IT.',
};

function getSsoError() {
  const code = new URLSearchParams(window.location.search).get('error');
  return code === 'sso' || code === 'unavailable' || code === 'access' || code === 'blocked' ? ssoErrors[code] : '';
}

function readRequestedView(): RequestedView {
  return readView(window.location.pathname, window.history.state, window.location.search);
}

export function App() {
  const [options, setOptions] = useState<AuthOptions | null>(null);
  const [session, showSession] = useState<Session | null>(null);
  const [expired, setExpired] = useState(false);
  const [requestedView, setRequestedView] = useState(readRequestedView);
  const [busy, setBusy] = useState(false);
  const [offline, setOffline] = useState(false);
  const [retry, setRetry] = useState(0);
  const [error, setError] = useState(getSsoError);
  const [unreadCount, setUnreadCount] = useState(0);
  const [unreadTick, setUnreadTick] = useState(0);
  /** Undefined shows the group of the screen, null shows none. */
  const [toggledGroup, setToggledGroup] = useState<string | null>();
  const sessionVersion = useRef(0);
  const focusAfterRoute = useRef(false);
  const currentLocation = useRef<{ address: string; tab: string | null; keepsFilters: boolean }>({ address: '', tab: null, keepsFilters: false });

  /** The role is remembered before the screens of the session load their data. */
  const setSession = useCallback((next: Session | null) => {
    rememberAssignment(next?.activeAssignment.id ?? null);
    showSession(next);
    if (next) setExpired(false);
  }, []);

  /** After a sign-in the tab goes on to the page that was asked for. */
  const openReturnAddress = useCallback(() => {
    const wanted = takeReturnAddress();
    if (wanted === null) return false;
    replacePage(wanted);
    setRequestedView(readRequestedView());
    return true;
  }, []);

  const sessionId = session?.id ?? null;
  const view = session ? resolveView(session.activeAssignment, requestedView) : null;
  const address = view ? addressOf(view) : '/login';
  const historyTab = view?.area === 'administration' ? view.tab : null;
  const pageTitle = view && session ? describeView(view, session) : 'Đăng nhập';

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([getAuthOptions(controller.signal), getSession(controller.signal)])
      .then(([nextOptions, nextSession]) => {
        if (controller.signal.aborted) return;
        if (nextSession === null) rememberReturnAddress(`${window.location.pathname}${window.location.search}`);
        else if (window.location.pathname === '/') openReturnAddress();
        setOptions(nextOptions);
        setSession(nextSession);
        setOffline(false);
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setOffline(true);
        setError('Không thể kết nối với máy chủ FMS. Hãy kiểm tra kết nối và thử lại.');
      });
    return () => controller.abort();
  }, [retry, setSession, openReturnAddress]);

  useEffect(() => sessionId ? onExpiredSession(() => setExpired(true)) : undefined, [sessionId]);

  useEffect(() => {
    currentLocation.current = { address, tab: historyTab, keepsFilters: view !== null && keepsAddressFilters(view) };
  }, [address, historyTab, view]);

  useEffect(() => {
    startPageHistory();
    const onPopState = (event: PopStateEvent) => {
      const nextAddress = `${window.location.pathname}${window.location.search}`;
      const rawTab = (window.history.state as { tab?: unknown } | null)?.tab;
      const nextTab = typeof rawTab === 'string' ? rawTab : null;
      const current = currentLocation.current;
      if (isAtCurrentPosition() && nextTab === current.tab) {
        acceptMove();
        event.stopImmediatePropagation();
        return;
      }
      const isSamePageAnchor = window.location.hash !== '' && nextTab === current.tab
        && (nextAddress === current.address || (current.keepsFilters && isSamePath(window.location.pathname, current.address)));
      if (isSamePageAnchor || (!current.keepsFilters && nextAddress === current.address && nextTab === current.tab)) {
        acceptMove();
        return;
      }
      if (!confirmLeaving()) {
        event.stopImmediatePropagation();
        undoMove(current.tab, current.address);
        return;
      }
      acceptMove();
      focusAfterRoute.current = true;
      setRequestedView(readRequestedView());
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  useEffect(() => {
    if (!focusAfterRoute.current) return;
    focusAfterRoute.current = false;
    document.getElementById('main-content')?.focus();
  }, [address, requestedView]);

  useEffect(() => {
    document.title = `${pageTitle} · FMS VKU`;
  }, [pageTitle]);

  useEffect(() => {
    if (!options) return;
    const savedTab = (window.history.state as { tab?: unknown } | null)?.tab;
    const currentTab = typeof savedTab === 'string' ? savedTab : null;
    if (view && keepsAddressFilters(view)) {
      if (isSamePath(window.location.pathname, address)) {
        if (window.location.pathname !== address || currentTab !== historyTab) replacePage(`${address}${window.location.search}`, historyTab);
        return;
      }
      replacePage(address, historyTab);
      return;
    }
    if (`${window.location.pathname}${window.location.search}` !== address || currentTab !== historyTab) replacePage(address, historyTab);
  }, [options, view, address, historyTab, requestedView]);

  useEffect(() => {
    if (!sessionId) return;
    const controller = new AbortController();
    getUnreadCount(controller.signal)
      .then(result => {
        if (!controller.signal.aborted) setUnreadCount(result.unread);
      })
      .catch(() => {});
    return () => controller.abort();
  }, [sessionId, address, unreadTick]);

  useEffect(() => {
    if (!sessionId) return;
    const onFocus = () => setUnreadTick(count => count + 1);
    window.addEventListener('focus', onFocus);
    return () => window.removeEventListener('focus', onFocus);
  }, [sessionId]);

  function navigate(next: View) {
    const isSameTab = next.area !== 'administration' || (view?.area === 'administration' && view.tab === next.tab);
    if (addressOf(next) !== address || !isSameTab) moveTo(next, addressOf(next));
  }

  /** Opens an address that may carry the filters of a list. */
  function followAddress(href: string) {
    if (!session) return;
    const { pathname, search } = new URL(href, window.location.origin);
    const next = resolveView(session.activeAssignment, readView(pathname, null, search));
    moveTo(next, keepsAddressFilters(next) ? `${addressOf(next)}${search}` : addressOf(next));
  }

  function moveTo(next: View, nextAddress: string) {
    if (!confirmLeaving()) return;
    focusAfterRoute.current = nextAddress !== address;
    setRequestedView(next);
    pushPage(next.area === 'administration' ? next.tab : null, nextAddress);
    if (nextAddress !== address) window.scrollTo(0, 0);
  }

  async function onSample(code: string) {
    setError('');
    setBusy(true);
    try {
      const next = await signInSample(code);
      setSession(next);
      if (!openReturnAddress()) setRequestedView(landing);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể đăng nhập bằng tài khoản mẫu. Vui lòng thử lại.');
    } finally { setBusy(false); }
  }

  async function onScope(id: string) {
    if (id === session?.activeAssignment.id) return;
    if (!confirmLeaving()) return;
    setError('');
    setBusy(true);
    sessionVersion.current += 1;
    try {
      const next = await changeScope(id);
      // The other role may not use the filters or tab of this one.
      const nextView = resolveView(next.activeAssignment, view ?? requestedView);
      replacePage(addressOf(nextView), nextView.area === 'administration' ? nextView.tab : null);
      setRequestedView(nextView);
      setSession(next);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể chuyển phạm vi.');
    } finally { setBusy(false); }
  }

  async function reloadSession() {
    const version = sessionVersion.current;
    try {
      const next = await getSession();
      if (version === sessionVersion.current) setSession(next);
    } catch {
      setError('Không thể cập nhật quyền của bạn. Hãy tải lại trang.');
    }
  }

  /** The person signed in again in another tab. What they typed here stays, unless another person signed in. */
  const resumeSession = useCallback(async () => {
    const next = await getSession().catch(() => null);
    if (next) setSession(next);
    return next !== null;
  }, [setSession]);

  async function onLogout() {
    if (!confirmLeaving()) return;
    setError('');
    setBusy(true);
    sessionVersion.current += 1;
    try {
      await logout();
      setSession(null);
      setUnreadCount(0);
    } catch {
      setError('Không thể đăng xuất. Vui lòng thử lại.');
    } finally {
      setBusy(false);
    }
  }

  const contextKey = `${session?.id}:${session?.activeAssignment.id ?? ''}`;
  const assignmentPicker = session && session.assignments.length > 1 && <label className="workspace-role-select real-scope">
    <span>Phạm vi làm việc</span>
    <select value={session.activeAssignment.id} onChange={event => void onScope(event.target.value)} disabled={busy}>
      {[...session.assignments].sort((a, b) => compareRoles(a.role, b.role)).map(grant => (
        <option value={grant.id} key={grant.id}>{roleLabels[grant.role]} · {formatAssignmentScope(grant)}</option>
      ))}
    </select>
  </label>;

  const notificationBell = session && <NotificationBell
    unread={unreadCount}
    active={view?.area === 'notifications'}
    onOpen={() => navigate({ area: 'notifications' })} />;

  const shownScreen = view && session ? screenOf(view, session) : null;
  const menu = session ? menuFor(session) : [];
  const shownGroup = menu.find(({ items }) => items.some(item => isShownBy(item, shownScreen)))?.label ?? null;
  const openGroup = toggledGroup === undefined ? shownGroup : toggledGroup;

  function openFromMenu(screen: Screen) {
    if (!session) return;
    setToggledGroup(undefined);
    navigate(viewOf(screen, session));
  }

  const navigation = menu.map(({ label, items }) => {
    const buttons = items.map(item => <button type="button" key={item.screen} aria-current={isShownBy(item, shownScreen) ? 'page' : undefined} onClick={() => openFromMenu(item.screen)}>
      <Icon name={item.icon} size={19} />{item.label}
    </button>);
    // A group of one would only add a click.
    if (items.length === 1) return buttons[0];
    return <WorkspaceNavGroup label={label} key={label} open={label === openGroup} isCurrent={label === shownGroup}
      onToggle={() => setToggledGroup(label === openGroup ? null : label)}>{buttons}</WorkspaceNavGroup>;
  });

  if (session && view) {
    const { className, area, current } = describeFrame(view, session);
    const hasTabs = shownScreen !== null && hasScopeTabs(shownScreen, menu);
    const resolveTarget = (item: Pick<NotificationItem, 'recordType' | 'openId' | 'recordName'>): NotificationTarget => {
      const target = resolveNotificationLink(session, item.recordType, item.openId, item.recordName);
      if (target.kind === 'open') return { kind: 'open', href: target.href, open: () => navigate(target.view) };
      return target;
    };
    const page = view.area === 'dashboard'
      ? <DashboardPage key={contextKey} session={session} onOpenAddress={followAddress} RequestDialog={DashboardRequestDialog} />
      : view.area === 'administration'
        ? <AdministrationPage key={contextKey} session={session} tab={view.tab} onOpenTab={tab => navigate({ area: 'administration', tab })} onOwnRightsChange={reloadSession} />
        : view.area === 'notifications'
          ? <NotificationsPage key={contextKey} resolveTarget={resolveTarget} onUnreadChange={() => setUnreadTick(count => count + 1)} />
          : view.area === 'history'
            ? <HistoryPage key={contextKey} />
            : view.area === 'account'
              ? <ProfilePage key={contextKey} session={session} />
              : view.area === 'lecturers'
                ? <LecturersPage key={contextKey} session={session} lecturerId={view.lecturerId} onOpen={lecturerId => navigate({ area: 'lecturers', lecturerId })} />
                : view.area === 'theses' || view.area === 'councils'
                  ? <ThesesPage key={contextKey} session={session} view={view} onOpen={navigate} />
                  : view.area === 'outputs' || view.area === 'my-research'
                    ? <ResearchPage key={contextKey} session={session} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />
                    : view.area === 'student-projects' || view.area === 'conferences'
                      ? <StudentResearchPage key={contextKey} session={session} view={view} onOpen={navigate} />
                      : view.area === 'programs' || view.area === 'syllabuses'
                        ? <CurriculumPage key={contextKey} session={session} view={view} onOpen={navigate} />
                        : view.area === 'faculty-rules' || view.area === 'workloads' || view.area === 'my-workload'
                          ? <WorkloadsPage key={contextKey} session={session} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />
                          : view.area === 'requests' || view.area === 'my-requests' || view.area === 'delegations'
                            ? <EOfficePage key={contextKey} session={session} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />
                            : view.area === 'labs' || view.area === 'lab-bookings' || view.area === 'equipment-reports'
                              ? <LabsPage key={contextKey} session={session} view={view} onOpen={navigate} />
                              : view.area === 'student-classes' || view.area === 'student-results' || view.area === 'scholarships' || view.area === 'grades' || view.area === 'advising-notes'
                                ? <AdvisingPage key={contextKey} session={session} view={view} onOpen={navigate} />
                                : <TeachingPage key={contextKey} session={session} view={view} onOpen={navigate} />;

    return <WorkspaceFrame
      className={className}
      navigation={navigation}
      navigationLabel={resolveAdminTab(session.activeAssignment.role, null) ? 'Quản trị' : 'Cá nhân'}
      context={<WorkspaceBreadcrumb area={area} current={current} />}
      account={<>
        {assignmentPicker}{notificationBell}
        {expired && <SessionExpiredDialog onResume={resumeSession} onClose={() => setExpired(false)} />}
        <WorkspaceUser name={session.name} role={roleLabels[session.activeAssignment.role]} />
      </>}
      onExit={() => void onLogout()}
      exitDisabled={busy}>
      <main className="workspace-main" id="main-content" tabIndex={-1}>
        {error && <p className="workspace-load-error" role="alert">{error}</p>}
        <PageBoundary resetKey={`${contextKey}:${address}:${historyTab ?? ''}`}>
          <Suspense fallback={<LoadingPanel />}>{page}</Suspense>
        </PageBoundary>
      </main>
    </WorkspaceFrame>;
  }

  return (
    <div className="app-shell">
      <header className="site-header">
        <img className="site-banner" src="/fms-vku-banner.webp" width="1440" height="480"
          alt="Đại học Đà Nẵng, Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn, Hệ thống quản lý Khoa" />
        <div className="university">
          <span className="logo-frame"><img src="/vku-logo.png" alt="VKU" width="66" height="49" /></span>
          <div className="university-name"><span>Đại học Việt – Hàn</span><strong>Hệ thống quản lý Khoa</strong></div>
        </div>
        <a className="portal-link" href={portalUrl} target="_blank" rel="noreferrer" aria-label="Cổng thông tin đào tạo">
          <span className="portal-link-full">Cổng thông tin đào tạo</span><span className="portal-link-short">Cổng đào tạo</span><Icon name="external" size={17} />
        </a>
      </header>

      <LoginPage
        ready={options !== null}
        ssoEnabled={options?.ssoEnabled ?? false}
        samples={options?.samples ?? []}
        busy={busy}
        error={error}
        offline={offline}
        onSignIn={() => options?.ssoEnabled ? window.location.assign(ssoUrl) : setError(ssoErrors.unavailable)}
        onSample={code => void onSample(code)}
        onRetry={() => { setOffline(false); setError(''); setRetry(value => value + 1); }} />

      <footer className="site-footer"><span>Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn</span><span>Hệ thống quản lý Khoa · VKU</span></footer>
    </div>
  );
}
