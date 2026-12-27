import { useState } from 'react';
import { ConfirmDialog } from '../../shared/Dialogs';
import { formatNumber } from '../../shared/format-number';
import { Icon } from '../../shared/Icons';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, ScreenMessages } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { useAction } from '../../shared/use-action';
import { describeEquipmentSummary } from './labs-api';
import type { EquipmentItem, RoomDetail } from './labs-api';
import { EquipmentConditionBadge, RoomStateBadge } from './LabsParts';
import { EquipmentForm } from './EquipmentForm';
import { ReportCreateDialog } from './ReportCreateDialog';
import { RoomForm } from './RoomForm';
import { RoomScheduleSection } from './RoomScheduleSection';

export function RoomScreen({ roomId, onDeleted, onBookRoom }: {
  roomId: string;
  onDeleted: (notice: string) => void;
  onBookRoom: (roomId: string) => void;
}) {
  const detail = useServerData<RoomDetail>(`/labs/rooms/${roomId}`);
  const action = useAction();
  const [editingRoom, setEditingRoom] = useState(false);
  const [deletingRoom, setDeletingRoom] = useState(false);
  const [deleteRoomSent, setDeleteRoomSent] = useState(false);
  const [equipmentForm, setEquipmentForm] = useState<'create' | EquipmentItem | null>(null);
  const [deletingEquipment, setDeletingEquipment] = useState<EquipmentItem | null>(null);
  const [deleteEquipmentSent, setDeleteEquipmentSent] = useState(false);
  const [reportingEquipment, setReportingEquipment] = useState<EquipmentItem | null>(null);

  if (!detail.data) {
    return <>
      <ScreenMessages action={action} sources={[detail]} />
      {detail.loading && <LoadingPanel />}
    </>;
  }

  const room = detail.data;
  const busy = action.busy || detail.loading || detail.error !== '';
  const formOpen = editingRoom || equipmentForm !== null;
  const visibleAction = formOpen ? { notice: action.notice, error: '' } : action;

  function confirmDeleteRoom() {
    const success = 'Đã xóa phòng Lab.';
    setDeleteRoomSent(true);
    void action.run({
      path: `/labs/rooms/${room.id}?${new URLSearchParams({ version: room.version })}`,
      method: 'DELETE',
      success,
      onSuccess: () => {
        setDeletingRoom(false);
        onDeleted(success);
      },
    });
  }

  function confirmDeleteEquipment() {
    if (!deletingEquipment) return;
    setDeleteEquipmentSent(true);
    void action.run({
      path: `/labs/equipment/${deletingEquipment.id}?${new URLSearchParams({ version: deletingEquipment.version })}`,
      method: 'DELETE',
      success: 'Đã xóa thiết bị.',
      onSuccess: () => {
        setDeletingEquipment(null);
        detail.reload();
      },
    });
  }

  function finishRoomEdit() {
    setEditingRoom(false);
    detail.reload();
  }

  function finishEquipmentForm() {
    setEquipmentForm(null);
    detail.reload();
  }

  function finishReport() {
    setReportingEquipment(null);
    detail.reload();
  }

  const showEquipmentActions = room.actions.canReport || room.actions.canManage;

  return <>
    <ScreenMessages action={visibleAction} sources={[detail]} />
    {editingRoom ? <RoomForm
      key={room.version}
      mode="edit"
      edited={room}
      action={action}
      onDone={finishRoomEdit}
      onCancel={() => { setEditingRoom(false); if (action.error) detail.reload(); }} /> : <>
      <article className="workspace-panel record-card" aria-label="Thông tin phòng Lab">
        <div className="record-card-head">
          <div className="record-head-title">
            <h2>{nameWithCode(room.name, room.code)}</h2>
            <RoomStateBadge inUse={room.inUse} />
          </div>
          <dl className="record-facts">
            <div><dt>Mã phòng</dt><dd className="workspace-tabular">{room.code}</dd></div>
            <div><dt>Khoa</dt><dd>{room.faculty.name}</dd></div>
            <div><dt>Sức chứa</dt><dd className="workspace-tabular">{formatNumber(room.capacity)} chỗ</dd></div>
            <div><dt>Thiết bị</dt><dd>{describeEquipmentSummary(room.equipmentCount, room.brokenCount)}</dd></div>
            <div><dt>Phiếu báo hỏng đang mở</dt><dd className="workspace-tabular">{formatNumber(room.openReports)}</dd></div>
          </dl>
        </div>
      </article>

      {(room.actions.canBook || room.actions.canManage) && (
        <div className="record-steps" role="group" aria-label="Thao tác phòng Lab">
          {room.actions.canBook && <button className="workspace-button workspace-primary" type="button" disabled={busy || !room.inUse} onClick={() => onBookRoom(room.id)}>
            <Icon name="calendar" size={18} />Đặt phòng này
          </button>}
          {room.actions.canManage && <>
            <button className="workspace-button" type="button" disabled={busy} onClick={() => setEditingRoom(true)}>Sửa phòng</button>
            <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => { setDeleteRoomSent(false); setDeletingRoom(true); }}>Xóa phòng</button>
          </>}
        </div>
      )}
    </>}

    <RoomScheduleSection roomId={room.id} />

    <section className="workspace-panel lab-equipment-panel" aria-label="Danh sách thiết bị" aria-busy={detail.loading}>
      <div className="workspace-panel-header">
        <h2>Thiết bị <span className="workspace-count">{formatNumber(room.equipment.length)}</span></h2>
        {room.actions.canManage && equipmentForm === null && (
          <button className="workspace-button" type="button" disabled={busy} onClick={() => setEquipmentForm('create')}>
            Thêm thiết bị
          </button>
        )}
      </div>
      {equipmentForm !== null && (
        <EquipmentForm
          key={equipmentForm === 'create' ? 'create' : `${equipmentForm.id}:${equipmentForm.version}`}
          roomId={room.id}
          edited={equipmentForm === 'create' ? undefined : equipmentForm}
          action={action}
          onDone={finishEquipmentForm}
          onCancel={() => { setEquipmentForm(null); if (action.error) detail.reload(); }} />
      )}
      {room.equipment.length > 0
        ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng thiết bị phòng Lab">
          <table className="workspace-table workspace-stack-table lab-table">
            <thead><tr>
              <th scope="col">Thiết bị</th>
              <th scope="col" className="workspace-num">Số lượng</th>
              <th scope="col">Tình trạng</th>
              {showEquipmentActions && <th scope="col">Thao tác</th>}
            </tr></thead>
            <tbody>{room.equipment.map(item => <tr key={item.id}>
              <th scope="row"><strong>{nameWithCode(item.name, item.code)}</strong></th>
              <td data-label="Số lượng" className="workspace-num">{formatNumber(item.quantity)}</td>
              <td data-label="Tình trạng">
                <div className="badge-list">
                  <EquipmentConditionBadge condition={item.condition} openReports={item.openReports} />
                  {item.openReports > 0 && <span className="lab-open-reports workspace-tabular">{formatNumber(item.openReports)} phiếu đang mở</span>}
                </div>
              </td>
              {showEquipmentActions && <td data-label="Thao tác">
                <div className="workspace-inline">
                  {room.actions.canReport && (
                    <button className="workspace-button" type="button" disabled={busy} onClick={() => setReportingEquipment(item)}>
                      Báo hỏng
                    </button>
                  )}
                  {room.actions.canManage && <>
                    <button className="workspace-button workspace-edit" type="button" disabled={busy} onClick={() => setEquipmentForm(item)}>
                      Sửa
                    </button>
                    <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={() => { setDeleteEquipmentSent(false); setDeletingEquipment(item); }}>
                      Xóa
                    </button>
                  </>}
                </div>
              </td>}
            </tr>)}</tbody>
          </table>
        </div>
        : <p className="workspace-empty">
          {room.actions.canManage
            ? 'Phòng này chưa có thiết bị. Chọn Thêm thiết bị để khai báo.'
            : 'Phòng này chưa có thiết bị nào.'}
        </p>}
    </section>

    {deletingRoom && <ConfirmDialog
      heading="Xóa phòng Lab"
      confirmLabel="Xóa phòng"
      danger
      busy={action.busy}
      error={deleteRoomSent ? action.error : ''}
      onConfirm={confirmDeleteRoom}
      onClose={() => { setDeletingRoom(false); if (action.error) detail.reload(); }}>
      <p>Xóa phòng <strong>{nameWithCode(room.name, room.code)}</strong>? Chỉ xóa được khi phòng chưa có thiết bị và chưa có lịch đặt.</p>
    </ConfirmDialog>}

    {deletingEquipment && <ConfirmDialog
      heading="Xóa thiết bị"
      confirmLabel="Xóa thiết bị"
      danger
      busy={action.busy}
      error={deleteEquipmentSent ? action.error : ''}
      onConfirm={confirmDeleteEquipment}
      onClose={() => { setDeletingEquipment(null); if (action.error) detail.reload(); }}>
      <p>Xóa thiết bị <strong>{nameWithCode(deletingEquipment.name, deletingEquipment.code)}</strong>? Chỉ xóa được khi thiết bị chưa có phiếu báo hỏng.</p>
    </ConfirmDialog>}

    {reportingEquipment && <ReportCreateDialog
      equipment={reportingEquipment}
      action={action}
      onDone={finishReport}
      onClose={() => { setReportingEquipment(null); if (action.error) detail.reload(); }} />}
  </>;
}
