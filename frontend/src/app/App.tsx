import { useCallback, useEffect, useRef, useState } from 'react';
import { AdvisingPage } from '../features/advising/AdvisingPage';
import { AdministrationPage } from '../features/auth/administration/AdministrationPage';
import { changeScope, getAuthOptions, getSession, logout, signInSample, ssoUrl } from '../features/auth/auth-api';
import type { AuthOptions } from '../features/auth/auth-api';
import { LoginPage } from '../features/auth/LoginPage';
import { ProfilePage } from '../features/auth/ProfilePage';
import { CurriculumPage } from '../features/curriculum/CurriculumPage';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { EOfficePage } from '../features/eoffice/EOfficePage';
import { RequestReviewDialog } from '../features/eoffice/RequestReviewDialog';
import { HistoryPage } from '../features/history/HistoryPage';
import { LabsPage } from '../features/labs/LabsPage';
import { LecturersPage } from '../features/lecturers/LecturersPage';
import { NotificationBell } from '../features/notifications/NotificationBell';
import { getUnreadCount } from '../features/notifications/notifications-api';
import type { NotificationItem, NotificationTarget } from '../features/notifications/notifications-api';
import { NotificationsPage } from '../features/notifications/NotificationsPage';
import { ResearchPage } from '../features/research/ResearchPage';
import { StudentResearchPage } from '../features/student-research/StudentResearchPage';
import { TeachingPage } from '../features/teaching/TeachingPage';
import { ThesesPage } from '../features/theses/ThesesPage';
import { WorkloadsPage } from '../features/workloads/WorkloadsPage';
import { isSamePath } from '../shared/address-query';
import { Icon } from '../shared/Icons';
import { compareRoles, roleLabels } from '../shared/roles';
import { formatAssignmentScope } from '../shared/session';
import type { Session } from '../shared/session';
import { onExpiredSession, rememberAssignment, rememberReturnAddress, takeReturnAddress } from '../shared/tab-session';
import { confirmLeaving } from '../shared/unsaved-changes';
import { WorkspaceNavGroup } from '../shared/WorkspaceFrame';
import { addressOf, hasScopeTabs, isShownBy, keepsAddressFilters, landing, menuFor, readView, resolveAdminTab, resolveNotificationLink, resolveView, screenOf, viewOf } from './navigation';
import type { Screen } from './navigation';
import { acceptMove, isAtCurrentPosition, pushPage, replacePage, startPageHistory, undoMove } from './page-history';
import type { RequestedView, View } from './navigation';
import { SessionExpiredDialog } from './SessionExpiredDialog';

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

function describeView(view: View, session: Session): string {
  if (view.area === 'dashboard') return 'Tổng quan';
  if (view.area === 'administration') return 'Quản trị';
  if (view.area === 'account') return 'Thông tin tài khoản';
  if (view.area === 'notifications') return 'Thông báo';
  if (view.area === 'history') return 'Lịch sử thao tác';
  if (view.area === 'plans') return 'Phân công giảng dạy';
  if (view.area === 'courses') return 'Học phần';
  if (view.area === 'my-teaching') return 'Lịch dạy của tôi';
  if (view.area === 'theses') return view.id === null ? 'Khóa luận tốt nghiệp' : 'Chi tiết khóa luận';
  if (view.area === 'councils') return 'Hội đồng bảo vệ';
  if (view.area === 'programs') return 'Chương trình đào tạo';
  if (view.area === 'syllabuses') return 'Đề cương học phần';
  if (view.area === 'my-research') return 'Nghiên cứu của tôi';
  if (view.area === 'outputs') return view.id === null ? 'Kê khai nghiên cứu' : 'Chi tiết công trình';
  if (view.area === 'student-projects') return view.id === null ? 'Sinh viên nghiên cứu' : 'Chi tiết đề tài';
  if (view.area === 'conferences') return view.id === null ? 'Hội thảo khoa học' : 'Chi tiết hội thảo';
  if (view.area === 'faculty-rules') return 'Hệ số và định mức';
  if (view.area === 'workloads') return 'Giờ cả năm';
  if (view.area === 'my-workload') return 'Giờ của tôi';
  if (view.area === 'requests') return view.id === null ? 'Đơn từ' : 'Chi tiết đơn từ';
  if (view.area === 'my-requests') return 'Đơn của tôi';
  if (view.area === 'delegations') return 'Ủy quyền';
  if (view.area === 'labs') return view.id === null ? 'Phòng và thiết bị' : 'Chi tiết phòng Lab';
  if (view.area === 'lab-bookings') return view.id === null ? 'Lịch đặt phòng' : 'Chi tiết lịch đặt phòng';
  if (view.area === 'equipment-reports') return 'Phiếu báo hỏng';
  if (view.area === 'student-classes') return view.id === null ? 'Lớp sinh viên' : 'Chi tiết lớp sinh viên';
  if (view.area === 'student-results') return view.id === null ? 'Kết quả học tập' : 'Kết quả học tập sinh viên';
  if (view.area === 'scholarships') return 'Học bổng';
  if (view.area === 'grades') return view.courseId === null ? 'Phổ điểm' : 'Phổ điểm học phần';
  if (view.area === 'advising-notes') return view.id === null ? 'Sổ tay cố vấn' : 'Chi tiết ghi nhận sổ tay';
  if (view.lecturerId === null) return roleLabels.Lecturer;
  return view.lecturerId === session.id ? 'Hồ sơ của tôi' : 'Hồ sơ giảng viên';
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
    const frame = {
      session,
      navigation,
      navigationLabel: resolveAdminTab(session.activeAssignment.role, null) ? 'Quản trị' : 'Cá nhân',
      onExit: () => void onLogout(),
      exitDisabled: busy,
      sessionError: error,
      accountControls: <>
        {assignmentPicker}{notificationBell}
        {expired && <SessionExpiredDialog onResume={resumeSession} onClose={() => setExpired(false)} />}
      </>,
    };
    const hasTabs = shownScreen !== null && hasScopeTabs(shownScreen, menu);
    const resolveTarget = (item: Pick<NotificationItem, 'recordType' | 'openId' | 'recordName'>): NotificationTarget => {
      const target = resolveNotificationLink(session, item.recordType, item.openId, item.recordName);
      if (target.kind === 'open') return { kind: 'open', href: target.href, open: () => navigate(target.view) };
      return target;
    };
    if (view.area === 'dashboard') return <DashboardPage key={contextKey} {...frame} onOpenAddress={followAddress} RequestDialog={RequestReviewDialog} />;
    if (view.area === 'administration') return <AdministrationPage key={contextKey} {...frame} tab={view.tab} onOpenTab={tab => navigate({ area: 'administration', tab })} onOwnRightsChange={reloadSession} />;
    if (view.area === 'notifications') return <NotificationsPage key={contextKey} {...frame} resolveTarget={resolveTarget} onUnreadChange={() => setUnreadTick(count => count + 1)} />;
    if (view.area === 'history') return <HistoryPage key={contextKey} {...frame} />;
    if (view.area === 'account') return <ProfilePage key={contextKey} {...frame} />;
    if (view.area === 'lecturers') return <LecturersPage key={contextKey} {...frame} lecturerId={view.lecturerId} onOpen={lecturerId => navigate({ area: 'lecturers', lecturerId })} />;
    if (view.area === 'theses' || view.area === 'councils') return <ThesesPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
    if (view.area === 'outputs' || view.area === 'my-research') return <ResearchPage key={contextKey} {...frame} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />;
    if (view.area === 'student-projects' || view.area === 'conferences') return <StudentResearchPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
    if (view.area === 'programs' || view.area === 'syllabuses') return <CurriculumPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
    if (view.area === 'faculty-rules' || view.area === 'workloads' || view.area === 'my-workload') return <WorkloadsPage key={contextKey} {...frame} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />;
    if (view.area === 'requests' || view.area === 'my-requests' || view.area === 'delegations') return <EOfficePage key={contextKey} {...frame} hasScopeTabs={hasTabs} view={view} onOpen={navigate} />;
    if (view.area === 'labs' || view.area === 'lab-bookings' || view.area === 'equipment-reports') return <LabsPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
    if (view.area === 'student-classes' || view.area === 'student-results' || view.area === 'scholarships' || view.area === 'grades' || view.area === 'advising-notes') return <AdvisingPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
    return <TeachingPage key={contextKey} {...frame} view={view} onOpen={navigate} />;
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
