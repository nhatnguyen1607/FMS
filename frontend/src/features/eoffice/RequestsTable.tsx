import { requestKindLabels } from '../../shared/request-words';
import { roleLabels } from '../../shared/roles';
import { formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import type { RequestSummary } from './eoffice-api';
import { CancelWaitingBadge, OverdueBadge, RequestLink, RequestStatusBadge } from './EOfficeParts';
import type { OpenView } from './EOfficeParts';

export function RequestsTable({ items, isOwnList, showFaculty, onOpen }: {
  items: readonly RequestSummary[];
  isOwnList: boolean;
  showFaculty: boolean;
  onOpen: OpenView;
}) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách đơn từ">
    <table className="workspace-table workspace-stack-table eoffice-table">
      <thead><tr>
        <th scope="col">Mã đơn</th>
        <th scope="col">Loại đơn</th>
        <th scope="col">Tiêu đề</th>
        {!isOwnList && <th scope="col">Người tạo</th>}
        {!isOwnList && showFaculty && <th scope="col">Khoa</th>}
        {!isOwnList && <th scope="col">Bộ môn</th>}
        <th scope="col">Đang chờ</th>
        <th scope="col">Trạng thái</th>
      </tr></thead>
      <tbody>{items.map(item => <tr key={item.id}>
        <th scope="row"><RequestLink id={item.id} onOpen={onOpen}>{item.code}</RequestLink></th>
        <td data-label="Loại đơn">{requestKindLabels[item.kind]}</td>
        <td data-label="Tiêu đề">{item.title}</td>
        {!isOwnList && <td data-label="Người tạo">{item.author.name}</td>}
        {!isOwnList && showFaculty && <td data-label="Khoa">{item.faculty.name}</td>}
        {!isOwnList && <td data-label="Bộ môn">{item.department?.name ?? <span className="workspace-muted">—</span>}</td>}
        <td data-label="Đang chờ">
          {item.current ? <div className="request-waiting">
            <strong>{roleLabels[item.current.role]}</strong>
            <span className="request-waiting-since">từ {formatTime(item.current.receivedAt)}</span>
            {item.current.mayDecide && <StatusBadge tone="warning">Chờ bạn duyệt</StatusBadge>}
          </div> : item.cancelRequestedAt && item.status === 'APPROVED' ? <div className="request-waiting">
            <strong>{roleLabels.Dean} xác nhận hủy</strong>
            <span className="request-waiting-since">từ {formatTime(item.cancelRequestedAt)}</span>
          </div> : <span className="workspace-muted">—</span>}
        </td>
        <td data-label="Trạng thái">
          <div className="badge-list">
            <RequestStatusBadge status={item.status} />
            {item.current?.overdue && <OverdueBadge />}
            {item.cancelRequestedAt && item.status === 'APPROVED' && <CancelWaitingBadge />}
          </div>
        </td>
      </tr>)}</tbody>
    </table>
  </div>;
}
