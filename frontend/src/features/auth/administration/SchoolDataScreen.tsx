import { useState } from 'react';
import { ConfirmDialog } from '../../../shared/Dialogs';
import { formatNumber } from '../../../shared/format-number';
import { LoadingPanel, ScreenMessages } from '../../../shared/ScreenMessages';
import { formatTime } from '../../../shared/semesters';
import { useServerData } from '../../../shared/server-data';
import { StatusBadge } from '../../../shared/StatusBadge';
import { useAction } from '../../../shared/use-action';
import { describeDelivery, describeGrantedLecturers, listReceived } from './school-data';
import type { Delivery, DeliveryPage } from './school-data';

export function SchoolDataScreen({ onShowMissingPeople }: { onShowMissingPeople: () => void }) {
  const deliveries = useServerData<DeliveryPage>('/school-data');
  const action = useAction();
  const last = deliveries.data?.items[0];
  const earlier = deliveries.data?.items.slice(1) ?? [];
  const missingPeople = deliveries.data?.missingPeople ?? 0;
  const waitingLecturers = deliveries.data?.waitingLecturers ?? 0;
  const [granting, setGranting] = useState(false);

  function receive() {
    void action.run({
      path: '/school-data/receive',
      method: 'POST',
      // The panel tells the result, which may be a list of mistakes.
      success: '',
      onSuccess: deliveries.reload,
    });
  }

  function grantLecturers() {
    void action.run<{ granted: number }>({
      path: '/users/lecturer-roles',
      method: 'POST',
      success: ({ granted }) => describeGrantedLecturers(granted),
      onSuccess: () => { setGranting(false); deliveries.reload(); },
    });
  }

  return <>
    <ScreenMessages action={action} sources={[deliveries]} />
    {waitingLecturers > 0 && <div className="workspace-notice tone-warning school-data-missing" role="status">
      <span>{formatNumber(waitingLecturers)} giảng viên trong danh sách nhân sự chưa có vai trò nên chưa dùng được FMS.</span>
      <button className="workspace-button" type="button" disabled={action.busy} onClick={() => setGranting(true)}>Cấp vai trò Giảng viên</button>
    </div>}
    {granting && <ConfirmDialog heading="Cấp vai trò Giảng viên" confirmLabel={`Cấp cho ${formatNumber(waitingLecturers)} người`}
      busy={action.busy} error={action.error} onConfirm={grantLecturers} onClose={() => setGranting(false)}>
      <p>Mỗi người nhận vai trò Giảng viên tại Khoa của Bộ môn ghi trong danh sách nhân sự.</p>
      <p>Người đang bị khóa, chưa có Bộ môn hoặc từng bị thu hồi quyền không nằm trong số này. Hãy cấp riêng cho họ ở Người dùng và quyền.</p>
    </ConfirmDialog>}
    {missingPeople > 0 && <div className="workspace-load-error school-data-missing" role="status">
      <span>{formatNumber(missingPeople)} người không còn trong danh sách nhân sự mới nhất nhưng vẫn vào được FMS. Hãy kiểm tra rồi thu hồi quyền hoặc khóa tài khoản.</span>
      <button className="workspace-button" type="button" onClick={onShowMissingPeople}>Xem danh sách</button>
    </div>}
    {!deliveries.data && deliveries.loading && <LoadingPanel />}
    {deliveries.data && <>
      <section className="workspace-panel" aria-label="Lần nạp gần nhất" aria-busy={action.busy || deliveries.loading}>
        <div className="workspace-panel-header admin-panel-header">
          <h2>Lần nạp gần nhất</h2>
          <button className="workspace-button workspace-primary" type="button" disabled={action.busy} onClick={receive}>
            {action.busy ? 'Đang nạp…' : 'Nạp lại dữ liệu'}
          </button>
        </div>
        <div className="school-data-body">
          <p className="workspace-muted">Đặt các tệp CSV mới vào thư mục dữ liệu trên máy chủ, rồi bấm Nạp lại dữ liệu. Có một lỗi là FMS không lưu dòng nào và giữ dữ liệu đang có.</p>
          {last ? <LastDelivery delivery={last} /> : <p>Chưa nạp lần nào.</p>}
        </div>
      </section>
      {earlier.length > 0 && <section className="workspace-panel school-data-earlier" aria-label="Các lần nạp trước">
        <div className="workspace-panel-header"><h2>Các lần nạp trước</h2></div>
        <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng các lần nạp trước">
          <table className="workspace-table admin-catalogue-table">
            <thead><tr><th scope="col">Thời gian</th><th scope="col">Người nạp</th><th scope="col">Kết quả</th></tr></thead>
            <tbody>{earlier.map(delivery => <tr key={delivery.id}>
              <th scope="row">{formatTime(delivery.at)}</th>
              <td data-label="Người nạp">{describePerson(delivery)}</td>
              <td data-label="Kết quả">{describeDelivery(delivery)}</td>
            </tr>)}</tbody>
          </table>
        </div>
      </section>}
    </>}
  </>;
}

function describePerson({ person }: Delivery): string {
  return person ?? 'Khi FMS khởi động';
}

function LastDelivery({ delivery }: { delivery: Delivery }) {
  const { received, problems, problemCount } = delivery;
  return <>
    <p className="school-data-result" role="status">
      <StatusBadge tone={received ? 'success' : 'danger'}>{received ? 'Đã nhận' : 'Có lỗi'}</StatusBadge>
      <strong>{describeDelivery(delivery)}</strong>
      <span className="workspace-muted">{formatTime(delivery.at)} · {describePerson(delivery)}</span>
    </p>
    {received && <dl className="school-data-counts">{listReceived(received).map(({ label, count }) => <div key={label}>
      <dt>{label}</dt><dd>{formatNumber(count)}</dd>
    </div>)}</dl>}
    {!received && <>
      <ol className="school-data-problems">{problems.map((problem, index) => <li key={index}>{problem}</li>)}</ol>
      {problemCount > problems.length && <p className="workspace-muted">Còn {formatNumber(problemCount - problems.length)} lỗi khác. Sửa các dòng trên rồi nạp lại để xem tiếp.</p>}
    </>}
  </>;
}
