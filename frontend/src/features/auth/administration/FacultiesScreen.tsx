import { useRef, useState } from 'react';
import { formatNumber } from '../../../shared/format-number';
import { Icon } from '../../../shared/Icons';
import { LoadingPanel, ScreenMessages } from '../../../shared/ScreenMessages';
import { useServerData } from '../../../shared/server-data';
import { StatCards } from '../../../shared/StatCards';
import type { StatItem } from '../../../shared/StatCards';
import { useAction } from '../../../shared/use-action';
import type { AccountPage, Faculty } from './administration-api';
import { NameForm, RowActions } from './CatalogueParts';
import { peoplePath } from './people-query';

function describeTotals(facultyCount?: number, peopleCount?: number, unassignedCount?: number): StatItem[] {
  const show = (count?: number) => count === undefined ? '—' : formatNumber(count);
  const everyoneHasRights = unassignedCount === 0;
  return [
    { label: 'Khoa', icon: 'building', tone: 'info', value: show(facultyCount), detail: 'Đơn vị đào tạo trực thuộc' },
    { label: 'Người dùng', icon: 'person', tone: 'success', value: show(peopleCount), detail: 'Tổng số người dùng trong hệ thống' },
    {
      label: 'Chưa có quyền',
      icon: everyoneHasRights ? 'check' : 'alert',
      tone: everyoneHasRights ? 'success' : 'warning',
      value: show(unassignedCount),
      detail: everyoneHasRights ? 'Tất cả người dùng đã có quyền' : 'Người dùng cần được cấp quyền',
    },
  ];
}

export function FacultiesScreen() {
  const faculties = useServerData<Faculty[]>('/faculties');
  const people = useServerData<AccountPage>(peoplePath({}, 1));
  const unassigned = useServerData<AccountPage>(peoplePath({ role: 'unassigned' }, 1));
  const action = useAction();
  const [editing, setEditing] = useState<Faculty | null>(null);
  const [name, setName] = useState('');
  const nameInput = useRef<HTMLInputElement>(null);

  const sources = [faculties, people, unassigned];
  const firstLoad = sources.some(source => source.loading && !source.data);
  const busy = action.busy || faculties.loading;

  function edit(faculty: Faculty | null) {
    setEditing(faculty);
    setName(faculty?.name ?? '');
    nameInput.current?.focus();
  }

  function save() {
    void action.run({
      path: editing ? `/faculties/${editing.id}` : '/faculties',
      method: editing ? 'PUT' : 'POST',
      body: { name },
      success: editing ? 'Đã cập nhật Khoa.' : 'Đã thêm Khoa.',
      onSuccess: () => { edit(null); faculties.reload(); },
    });
  }

  function remove(faculty: Faculty) {
    if (!window.confirm(`Xóa ${faculty.name}?`)) return;
    void action.run({
      path: `/faculties/${faculty.id}`,
      method: 'DELETE',
      success: 'Đã xóa Khoa.',
      onSuccess: () => {
        if (editing?.id === faculty.id) edit(null);
        faculties.reload();
      },
    });
  }

  return <>
    <ScreenMessages action={action} sources={sources} />
    {firstLoad && <LoadingPanel />}
    {!firstLoad && faculties.data && <>
      <StatCards title="Tổng quan quản trị" hideTitle items={describeTotals(faculties.data.length, people.data?.total, unassigned.data?.total)} />
      <div className="admin-columns">
        <section className="workspace-panel" aria-label="Danh sách Khoa" aria-busy={faculties.loading}>
          <div className="workspace-panel-header"><h2>Danh sách Khoa <span className="workspace-count">{formatNumber(faculties.data.length)}</span></h2></div>
          {faculties.data.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách Khoa">
            <table className="workspace-table admin-catalogue-table">
              <thead><tr>
                <th scope="col">Khoa</th>
                <th scope="col" className="workspace-num">Bộ môn</th>
                <th scope="col" className="workspace-num">Người dùng</th>
                <th scope="col">Thao tác</th>
              </tr></thead>
              <tbody>{faculties.data.map(faculty => <tr key={faculty.id}>
                <th scope="row"><div className="catalogue-name"><span className="entity-icon"><Icon name="building" size={19} /></span><strong>{faculty.name}</strong></div></th>
                <td className="workspace-num" data-label="Bộ môn">{formatNumber(faculty.departmentCount)}</td>
                <td className="workspace-num" data-label="Người dùng">{formatNumber(faculty.userCount)}</td>
                <td className="admin-actions-cell">
                  <RowActions name={faculty.name} busy={busy} onEdit={() => edit(faculty)} onDelete={() => remove(faculty)} />
                </td>
              </tr>)}</tbody>
            </table>
          </div> : <p className="workspace-empty">Chưa có Khoa nào. Nhập tên ở biểu mẫu Thêm Khoa để tạo Khoa đầu tiên.</p>}
        </section>
        <NameForm noun="Khoa" editing={editing !== null} name={name} inputRef={nameInput} busy={busy}
          onNameChange={setName} onSubmit={save} onCancel={() => edit(null)} />
      </div>
    </>}
  </>;
}
