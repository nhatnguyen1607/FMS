import { useCallback, useState } from 'react';
import type { ReactNode } from 'react';
import { useAddressQuery } from '../../shared/address-query';
import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import type { Session } from '../../shared/session';
import { WorkspaceBreadcrumb, WorkspaceFrame, WorkspaceUser } from '../../shared/WorkspaceFrame';
import { BookingScreen } from './BookingScreen';
import { BookingsScreen } from './BookingsScreen';
import { labsAddress } from './labs-address';
import type { LabsView } from './labs-address';
import { emptyBookingsQuery, emptyReportsQuery, emptyRoomsQuery } from './labs-query';
import { ReportsScreen } from './ReportsScreen';
import { RoomScreen } from './RoomScreen';
import { RoomsScreen } from './RoomsScreen';
import './labs.css';

function describeScreen(view: LabsView, facultyName: string | null): { heading: string; subtitle: string } {
  const scope = facultyName ? `thuộc ${facultyName}` : 'trong toàn trường';
  if (view.area === 'equipment-reports') {
    return view.id === null
      ? { heading: 'Phiếu báo hỏng', subtitle: `Theo dõi và xử lý thiết bị hỏng ${scope}` }
      : { heading: 'Chi tiết phiếu báo hỏng', subtitle: 'Mô tả hỏng hóc, người xử lý và kết quả' };
  }
  if (view.area === 'lab-bookings') {
    return view.id === null
      ? { heading: 'Lịch đặt phòng', subtitle: `Đăng ký và duyệt sử dụng phòng Lab ${scope}` }
      : { heading: 'Chi tiết lịch đặt phòng', subtitle: 'Thông tin đặt phòng, cảnh báo trùng lịch và quyết định duyệt' };
  }
  return view.id === null
    ? { heading: 'Phòng và thiết bị', subtitle: `Danh sách phòng thí nghiệm, thực hành và thiết bị ${scope}` }
    : { heading: 'Chi tiết phòng Lab', subtitle: 'Thông tin phòng, lịch sử dụng theo tuần và thiết bị' };
}

export function LabsPage({ session, view, navigation, navigationLabel, onExit, exitDisabled, sessionError, accountControls, onOpen }: {
  session: Session;
  view: LabsView;
  navigation: ReactNode;
  navigationLabel: string;
  onExit: () => void;
  exitDisabled: boolean;
  sessionError: string;
  accountControls?: ReactNode;
  onOpen: (view: LabsView) => void;
}) {
  const [roomsQuery, setRoomsQuery] = useAddressQuery(labsAddress({ area: 'labs', id: null }), emptyRoomsQuery);
  const [bookingsQuery, setBookingsQuery] = useAddressQuery(labsAddress({ area: 'lab-bookings', id: null }), emptyBookingsQuery);
  const [reportsQuery, setReportsQuery] = useAddressQuery(labsAddress({ area: 'equipment-reports', id: null }), emptyReportsQuery);
  const [prefillRoomId, setPrefillRoomId] = useState<string | null>(null);
  const [roomsNotice, setRoomsNotice] = useState('');
  const forgetRoom = useCallback(() => setPrefillRoomId(null), []);
  const forgetNotice = useCallback(() => setRoomsNotice(''), []);

  const active = session.activeAssignment;
  const { heading, subtitle } = describeScreen(view, active.facultyName);
  const backView: LabsView | null = view.id === null ? null : { area: view.area, id: null };

  function showRoomsAfterDelete(notice: string) {
    setRoomsNotice(notice);
    onOpen({ area: 'labs', id: null });
  }

  function openBookingForRoom(roomId: string) {
    setPrefillRoomId(roomId);
    onOpen({ area: 'lab-bookings', id: null });
  }

  return <WorkspaceFrame
    className="labs"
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
          <AppLink className="workspace-button workspace-back" href={labsAddress(backView)} onFollow={() => onOpen(backView)}>
            Về danh sách
          </AppLink>
        )}
      </div>
      {sessionError && <p className="workspace-load-error" role="alert">{sessionError}</p>}
      {view.area === 'labs' && (view.id === null
        ? <RoomsScreen initialNotice={roomsNotice} onNoticeTaken={forgetNotice} active={active} query={roomsQuery} onQueryChange={setRoomsQuery} onOpen={onOpen} />
        : <RoomScreen key={view.id} roomId={view.id} onDeleted={showRoomsAfterDelete} onBookRoom={openBookingForRoom} />)}
      {view.area === 'lab-bookings' && (view.id === null
        ? <BookingsScreen
          active={active}
          query={bookingsQuery}
          initialRoomId={prefillRoomId}
          onRoomTaken={forgetRoom}
          onQueryChange={setBookingsQuery}
          onOpen={onOpen} />
        : <BookingScreen key={view.id} bookingId={view.id} onOpen={onOpen} />)}
      {view.area === 'equipment-reports' && (
        <ReportsScreen key={view.id} reportId={view.id} active={active} query={reportsQuery} onQueryChange={setReportsQuery} onOpen={onOpen} />
      )}
    </main>
  </WorkspaceFrame>;
}
