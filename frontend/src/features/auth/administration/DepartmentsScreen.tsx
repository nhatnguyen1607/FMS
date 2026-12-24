import { useRef, useState } from 'react';
import { formatNumber } from '../../../shared/format-number';
import { Icon } from '../../../shared/Icons';
import { LoadingPanel, ScreenMessages } from '../../../shared/ScreenMessages';
import { useServerData } from '../../../shared/server-data';
import type { Session } from '../../../shared/session';
import { useAction } from '../../../shared/use-action';
import type { Department, Faculty } from './administration-api';
import { NameForm, RowActions } from './CatalogueParts';

export function DepartmentsScreen({ session }: { session: Session }) {
  const isAdmin = session.activeAssignment.role === 'Admin';
  const departments = useServerData<Department[]>('/departments');
  const faculties = useServerData<Faculty[]>('/faculties');
  const action = useAction();
  const [filterFacultyId, setFilterFacultyId] = useState('');
  const [newFacultyId, setNewFacultyId] = useState(session.activeAssignment.facultyId ?? '');
  const [editing, setEditing] = useState<Department | null>(null);
  const [name, setName] = useState('');
  const nameInput = useRef<HTMLInputElement>(null);

  const sources = [departments, faculties];
  const firstLoad = sources.some(source => source.loading && !source.data);
  const busy = action.busy || departments.loading;
  const shown = departments.data?.filter(department => !filterFacultyId || department.facultyId === filterFacultyId) ?? [];

  function filterByFaculty(facultyId: string) {
    setFilterFacultyId(facultyId);
    setNewFacultyId(facultyId);
  }

  function edit(department: Department | null) {
    setEditing(department);
    setName(department?.name ?? '');
    nameInput.current?.focus();
  }

  function save() {
    void action.run({
      path: editing ? `/departments/${editing.id}` : '/departments',
      method: editing ? 'PUT' : 'POST',
      body: editing ? { name } : { facultyId: newFacultyId, name },
      success: editing ? 'Đã cập nhật Bộ môn.' : 'Đã thêm Bộ môn.',
      onSuccess: () => { edit(null); departments.reload(); },
    });
  }

  function remove(department: Department) {
    if (!window.confirm(`Xóa ${department.name} của ${department.facultyName}?`)) return;
    void action.run({
      path: `/departments/${department.id}`,
      method: 'DELETE',
      success: 'Đã xóa Bộ môn.',
      onSuccess: () => {
        if (editing?.id === department.id) edit(null);
        departments.reload();
      },
    });
  }

  return <>
    <ScreenMessages action={action} sources={sources} />
    {firstLoad && <LoadingPanel />}
    {!firstLoad && departments.data && faculties.data && <div className="admin-columns">
      <section className="workspace-panel" aria-label="Danh sách Bộ môn" aria-busy={departments.loading}>
        <div className="workspace-panel-header admin-panel-header">
          <h2>Danh sách Bộ môn <span className="workspace-count" role="status">{formatNumber(shown.length)}</span></h2>
          {isAdmin && <label className="admin-panel-filter">Khoa
            <select value={filterFacultyId} onChange={event => filterByFaculty(event.target.value)}>
              <option value="">Tất cả Khoa</option>
              {faculties.data.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
            </select>
          </label>}
        </div>
        {shown.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách Bộ môn">
          <table className="workspace-table admin-catalogue-table">
            <thead><tr>
              <th scope="col">Bộ môn</th>
              <th scope="col">Khoa</th>
              <th scope="col" className="workspace-num">Người dùng</th>
              <th scope="col">Thao tác</th>
            </tr></thead>
            <tbody>{shown.map(department => <tr key={department.id}>
              <th scope="row"><div className="catalogue-name"><span className="entity-icon"><Icon name="branches" size={19} /></span><strong>{department.name}</strong></div></th>
              <td data-label="Khoa">{department.facultyName}</td>
              <td className="workspace-num" data-label="Người dùng">{formatNumber(department.userCount)}</td>
              <td className="admin-actions-cell">
                <RowActions name={department.name} busy={busy} onEdit={() => edit(department)} onDelete={() => remove(department)} />
              </td>
            </tr>)}</tbody>
          </table>
        </div> : <p className="workspace-empty">{filterFacultyId ? 'Khoa này chưa có Bộ môn nào.' : 'Chưa có Bộ môn nào.'} Nhập tên ở biểu mẫu Thêm Bộ môn để tạo Bộ môn đầu tiên.</p>}
      </section>
      <NameForm noun="Bộ môn" editing={editing !== null} name={name} inputRef={nameInput} busy={busy}
        onNameChange={setName} onSubmit={save} onCancel={() => edit(null)}>
        {isAdmin && (editing
          ? <div className="workspace-field">
            <span className="workspace-field-label">Khoa</span>
            <p className="admin-fixed-value">{editing.facultyName}</p>
          </div>
          : <label>Khoa
            <select value={newFacultyId} onChange={event => setNewFacultyId(event.target.value)} required>
              <option value="" disabled>Chọn Khoa</option>
              {faculties.data.map(faculty => <option value={faculty.id} key={faculty.id}>{faculty.name}</option>)}
            </select>
          </label>)}
      </NameForm>
    </div>}
  </>;
}
