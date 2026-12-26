import { useCallback, useEffect, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { roomStateLabels } from '../../shared/lab-words';
import { changeFilters, hasActiveFilters } from '../../shared/list-query';
import { FacultyFilter, FilterBar, SearchFilter } from '../../shared/ListFilters';
import { nameWithCode } from '../../shared/names';
import { Pager } from '../../shared/Pager';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { StatusStrip } from '../../shared/StatusStrip';
import { useAction } from '../../shared/use-action';
import { useLastPage, useSearchText } from '../../shared/use-list-controls';
import { canManageRooms } from './labs-access';
import { describeEquipmentSummary } from './labs-api';
import type { NamedRef, RoomPage } from './labs-api';
import { emptyRoomsQuery, roomsPath, toggleRoomGroup } from './labs-query';
import type { RoomsQuery } from './labs-query';
import { RoomLink, RoomStateBadge } from './LabsParts';
import type { OpenView } from './LabsParts';
import { RoomForm } from './RoomForm';

const noun = 'phòng Lab';

export function RoomsScreen({ initialNotice, onNoticeTaken, active, query, onQueryChange, onOpen }: {
  initialNotice: string;
  onNoticeTaken: () => void;
  active: Assignment;
  query: RoomsQuery;
  onQueryChange: Dispatch<SetStateAction<RoomsQuery>>;
  onOpen: OpenView;
}) {
  const isAdmin = canManageRooms(active);
  const rooms = useServerData<RoomPage>(roomsPath(query));
  const faculties = useServerData<NamedRef[]>(isAdmin ? '/faculties' : null);
  const action = useAction();
  const [creating, setCreating] = useState(false);
  const [arrivalNotice] = useState(initialNotice);
  useEffect(onNoticeTaken, [onNoticeTaken]);

  const showPage = useCallback((page: number) => onQueryChange(old => ({ ...old, page })), [onQueryChange]);
  const change = useCallback((changes: Partial<Omit<RoomsQuery, 'page'>>) => onQueryChange(old => changeFilters(old, changes)), [onQueryChange]);
  const applySearch = useCallback((search: string) => change({ search }), [change]);
  const [searchText, setSearchText] = useSearchText(query.search, applySearch);
  useLastPage(rooms, query.page, showPage);

  function clearFilters() {
    setSearchText('');
    onQueryChange(emptyRoomsQuery);
  }

  function finishCreating() {
    setCreating(false);
    clearFilters();
    rooms.reload();
  }

  const visibleAction = { notice: action.notice || arrivalNotice, error: creating ? '' : action.error };
  const filtered = hasActiveFilters(query);

  return <>
    <ScreenMessages action={visibleAction} sources={[faculties, rooms]} />
    {rooms.data && <StatusStrip
      label="Số phòng Lab theo trạng thái"
      stations={[
        {
          key: 'inUse',
          label: roomStateLabels.inUse,
          amount: rooms.data.counts.inUse,
          pressed: query.inUse === 'true' && query.broken === '',
          onChoose: () => change(toggleRoomGroup(query, { inUse: 'true' })),
        },
        {
          key: 'stopped',
          label: roomStateLabels.stopped,
          amount: rooms.data.counts.stopped,
          pressed: query.inUse === 'false' && query.broken === '',
          onChoose: () => change(toggleRoomGroup(query, { inUse: 'false' })),
        },
      ]}
      alerts={[{
        key: 'broken',
        icon: 'alert',
        tone: 'warning',
        label: 'Có thiết bị hỏng',
        amount: rooms.data.counts.broken,
        pressed: query.broken === 'true',
        onChoose: () => change(toggleRoomGroup(query, { broken: 'true' })),
      }]} />}
    <FilterBar label="Bộ lọc phòng Lab" total={rooms.data?.total} noun={noun} active={filtered} onClear={clearFilters}>
      <SearchFilter label="Tìm phòng" placeholder="Mã phòng hoặc tên phòng" value={searchText} onChange={setSearchText} />
      {isAdmin && <FacultyFilter faculties={faculties.data ?? []} value={query.facultyId} onChange={facultyId => change({ facultyId })} />}
      <label>Trạng thái
        <select value={query.inUse} onChange={event => change({ inUse: event.target.value as '' | 'true' | 'false', broken: '' })}>
          <option value="">Tất cả trạng thái</option>
          <option value="true">{roomStateLabels.inUse}</option>
          <option value="false">{roomStateLabels.stopped}</option>
        </select>
      </label>
    </FilterBar>
    {!creating && isAdmin && <div className="workspace-actions">
      <button className="workspace-button workspace-primary" type="button" onClick={() => setCreating(true)}>
        <Icon name="research" size={18} />Thêm phòng
      </button>
    </div>}
    {creating && <RoomForm mode="create" action={action} onDone={finishCreating} onCancel={() => setCreating(false)} />}
    {rooms.data && <section className="workspace-panel" aria-label="Danh sách phòng Lab" aria-busy={rooms.loading}>
      {rooms.data.items.length > 0
        ? <>
          <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách phòng Lab">
            <table className="workspace-table workspace-stack-table lab-table">
              <thead><tr>
                <th scope="col">Phòng</th>
                {isAdmin && <th scope="col">Khoa</th>}
                <th scope="col" className="workspace-num">Sức chứa</th>
                <th scope="col">Thiết bị</th>
                <th scope="col">Trạng thái</th>
              </tr></thead>
              <tbody>{rooms.data.items.map(room => <tr key={room.id}>
                <th scope="row">
                  <RoomLink id={room.id} onOpen={onOpen}>{nameWithCode(room.name, room.code)}</RoomLink>
                </th>
                {isAdmin && <td data-label="Khoa">{room.faculty.name}</td>}
                <td data-label="Sức chứa" className="workspace-num">{formatNumber(room.capacity)} chỗ</td>
                <td data-label="Thiết bị">{describeEquipmentSummary(room.equipmentCount, room.brokenCount)}</td>
                <td data-label="Trạng thái"><RoomStateBadge inUse={room.inUse} /></td>
              </tr>)}</tbody>
            </table>
          </div>
          <Pager data={rooms.data} page={query.page} noun={noun} onPageChange={showPage} />
        </>
        : <p className="workspace-empty">
          {filtered
            ? 'Không có phòng Lab nào khớp bộ lọc.'
            : isAdmin
              ? 'Chưa có phòng Lab nào. Chọn Thêm phòng để tạo phòng đầu tiên.'
              : 'Chưa có phòng Lab nào trong phạm vi của bạn.'}
        </p>}
    </section>}
    {!rooms.data && rooms.error === '' && <LoadingPanel />}
  </>;
}
