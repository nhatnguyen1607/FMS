import { useCallback, useEffect, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { DateInput } from '../../shared/DateInput';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { DepartmentFilter, FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { formatDay } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusBadge } from '../../shared/StatusBadge';
import { StatusStrip } from '../../shared/StatusStrip';
import { describePeriods } from '../../shared/timetable';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { BookingForm } from './BookingForm';
import {
  canApproveBookings,
  canBookLabs,
  canFilterBookingsByDepartment,
  canManageRooms,
} from './labs-access';
import { bookingStatuses } from './labs-api';
import type {
  BookingCounts,
  BookingPage,
  BookingStatus,
  DepartmentOption,
  NamedRef,
  RoomPage,
} from './labs-api';
import {
  bookingsPath,
  emptyBookingsQuery,
  isInvalidDateRange,
  roomOptionsListPath,
  toggleBookingGroup,
} from './labs-query';
import type { BookingsQuery } from './labs-query';
import { BookingLink, BookingStatusBadge, BookingWarnings } from './LabsParts';
import type { OpenView } from './LabsParts';

const noun = 'lịch đặt';
const stations: readonly [BookingStatus, keyof BookingCounts][] = [
  ['PENDING', 'pending'],
  ['APPROVED', 'approved'],
  ['REJECTED', 'rejected'],
  ['CANCELLED', 'cancelled'],
];

export function BookingsScreen({ active, query, initialRoomId, onRoomTaken, onQueryChange, onOpen }: {
  active: Assignment;
  query: BookingsQuery;
  initialRoomId: string | null;
  onRoomTaken: () => void;
  onQueryChange: Dispatch<SetStateAction<BookingsQuery>>;
  onOpen: OpenView;
}) {
  const isAdmin = canManageRooms(active);
  const mayBook = canBookLabs(active);
  const mayApprove = canApproveBookings(active);
  const showsDepartment = active.role !== 'Lecturer';
  const filtersByDepartment = canFilterBookingsByDepartment(active);
  const invalidRange = isInvalidDateRange(query);

  const bookings = useServerData<BookingPage>(bookingsPath(query));
  const rooms = useServerData<RoomPage>(roomOptionsListPath(isAdmin ? query.facultyId : undefined));
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const departments = useServerData<DepartmentOption[]>(filtersByDepartment ? '/lecturers/departments' : null);
  const action = useAction();
  const [creating, setCreating] = useState(() => mayBook && initialRoomId !== null);
  const [chosenRoomId, setChosenRoomId] = useState(initialRoomId);
  useEffect(onRoomTaken, [onRoomTaken]);
  const [createdResult, setCreatedResult] = useState<{ id?: string; warnings: string[] } | null>(null);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<BookingsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(bookings, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyBookingsQuery);
  }

  function finishCreating(result: { id?: string; warnings: string[] }) {
    setCreating(false);
    setCreatedResult(result.warnings.length > 0 ? result : null);
    setChosenRoomId(null);
    clearFilters();
    bookings.reload();
  }

  function cancelCreating() {
    setCreating(false);
    setChosenRoomId(null);
  }

  const visibleAction = creating ? { notice: action.notice, error: '' } : action;
  const filtered = hasActiveFilters(query);

  return <>
    <ScreenMessages action={visibleAction} sources={[faculties, departments, rooms, bookings]} />
    {invalidRange && <p className="workspace-load-error" role="alert">Từ ngày phải trước hoặc bằng đến ngày.</p>}
    {createdResult && (
      <BookingWarnings
        title="Lưu ý sau khi gửi lịch đặt"
        warnings={createdResult.warnings}
        footer={createdResult.id && (
          <BookingLink id={createdResult.id} onOpen={onOpen}>Mở lịch vừa đặt</BookingLink>
        )} />
    )}
    {bookings.data && <StatusStrip
      label="Số lịch đặt phòng theo trạng thái"
      stations={stations.map(([status, key]) => ({
        key: status,
        label: bookingStatuses[status].label,
        amount: bookings.data!.counts[key],
        pressed: query.status === status && query.waiting === '',
        onChoose: () => change(toggleBookingGroup(query, { status })),
      }))}
      alerts={mayApprove ? [{
        key: 'waiting',
        icon: 'clock',
        tone: 'warning',
        label: 'Chờ bạn duyệt',
        amount: bookings.data.counts.waiting,
        pressed: query.waiting === 'true',
        onChoose: () => change(toggleBookingGroup(query, { waiting: 'true' })),
      }] : []} />}
    <div className="lab-bookings-toolbar">
      <FilterBar label="Bộ lọc lịch đặt phòng" total={bookings.data?.total} noun={noun} active={filtered} onClear={clearFilters}>
        <SearchFilter label="Tìm lịch đặt" placeholder="Mục đích, phòng hoặc người đặt" value={searchText} onChange={setSearchText} />
        <label>Phòng Lab
          <select value={query.roomId} onChange={event => change({ roomId: event.target.value })}>
            <option value="">Tất cả phòng</option>
            {(rooms.data?.items ?? []).map(room => (
              <option value={room.id} key={room.id}>{nameWithCode(room.name, room.code)}</option>
            ))}
          </select>
        </label>
        <label>Trạng thái
          <select value={query.status} onChange={event => change({ status: event.target.value as '' | BookingStatus, waiting: '' })}>
            <option value="">Tất cả trạng thái</option>
            {stations.map(([status]) => <option value={status} key={status}>{bookingStatuses[status].label}</option>)}
          </select>
        </label>
        {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId, departmentId: '', roomId: '' })} />}
        {filtersByDepartment && <DepartmentFilter
          departments={departments.data ?? []}
          facultyId={isAdmin ? query.facultyId : active.facultyId}
          value={query.departmentId}
          onChange={departmentId => change({ departmentId })} />}
        <label>Từ ngày
          <DateInput value={query.from} max={query.to || undefined} onChange={day => change({ from: day })} />
        </label>
        <label>Đến ngày
          <DateInput value={query.to} min={query.from || undefined} onChange={day => change({ to: day })} />
        </label>
      </FilterBar>
    </div>
    {!creating && mayBook && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => { setCreatedResult(null); setCreating(true); }}>
        <Icon name="calendar" size={18} />Đặt phòng
      </button>
    </div>}
    {creating && <BookingForm
      mode="create"
      initialRoomId={chosenRoomId ?? undefined}
      action={action}
      onDone={finishCreating}
      onCancel={cancelCreating} />}
    {bookings.data && !invalidRange ? <section className="workspace-panel" aria-label="Danh sách lịch đặt phòng" aria-busy={bookings.loading}>
      {bookings.data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng lịch đặt phòng">
            <table className="workspace-table workspace-stack-table lab-table">
              <thead><tr>
                <th scope="col">Phòng</th>
                <th scope="col">Thời gian</th>
                <th scope="col">Mục đích</th>
                <th scope="col" className="workspace-num">Số người</th>
                <th scope="col">Người đặt</th>
                {showsDepartment && <th scope="col">Bộ môn</th>}
                <th scope="col">Trạng thái</th>
              </tr></thead>
              <tbody>{bookings.data.items.map(item => <tr key={item.id}>
                <th scope="row">
                  <BookingLink id={item.id} onOpen={onOpen}>{nameWithCode(item.room.name, item.room.code)}</BookingLink>
                </th>
                <td data-label="Thời gian" className="workspace-tabular lab-time-cell">
                  {formatDay(item.usedOn)}, {describePeriods(item)}
                </td>
                <td data-label="Mục đích">{item.purpose}</td>
                <td data-label="Số người" className="workspace-num">{formatNumber(item.peopleCount)}</td>
                <td data-label="Người đặt">{item.bookedBy.name}</td>
                {showsDepartment && <td data-label="Bộ môn">{item.department?.name ?? <span className="workspace-muted">—</span>}</td>}
                <td data-label="Trạng thái">
                  <div className="badge-list">
                    <BookingStatusBadge status={item.status} />
                    {item.mayDecide && <StatusBadge tone="warning">Chờ bạn duyệt</StatusBadge>}
                  </div>
                </td>
              </tr>)}</tbody>
            </table>
          </div>
          <Pager data={bookings.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có lịch đặt phòng nào khớp bộ lọc.'
            : mayBook
              ? 'Chưa có lịch đặt phòng nào. Chọn Đặt phòng để tạo lịch đầu tiên.'
              : 'Chưa có lịch đặt phòng nào trong phạm vi của bạn.'}
        </p>}
    </section> : !invalidRange && bookings.error === '' && <LoadingPanel />}
  </>;
}
