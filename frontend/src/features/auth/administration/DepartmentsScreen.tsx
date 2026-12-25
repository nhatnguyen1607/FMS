import { useState } from 'react';
import { formatNumber } from '../../../shared/format-number';
import { Icon } from '../../../shared/Icons';
import { LoadingPanel, SourceErrors } from '../../../shared/ScreenMessages';
import { useServerData } from '../../../shared/server-data';
import type { Session } from '../../../shared/session';
import type { Department, Faculty } from './administration-api';

export function DepartmentsScreen({ session }: { session: Session }) {
  const isAdmin = session.activeAssignment.role === 'Admin';
  const departments = useServerData<Department[]>('/departments');
  const faculties = useServerData<Faculty[]>('/faculties');
  const [filterFacultyId, setFilterFacultyId] = useState('');

  const sources = [departments, faculties];
  const firstLoad = sources.some(source => source.loading && !source.data);
  const shown = departments.data?.filter(department => !filterFacultyId || department.facultyId === filterFacultyId) ?? [];

  return <>
    <SourceErrors sources={sources} />
    {firstLoad && <LoadingPanel />}
    {!firstLoad && departments.data && faculties.data && <section className="workspace-panel" aria-label="Danh sách Bộ môn" aria-busy={departments.loading}>
      <div className="workspace-panel-header admin-panel-header">
        <h2>Danh sách Bộ môn <span className="workspace-count" role="status">{formatNumber(shown.length)}</span></h2>
        {isAdmin && <label className="admin-panel-filter">Khoa
          <select value={filterFacultyId} onChange={event => setFilterFacultyId(event.target.value)}>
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
          </tr></thead>
          <tbody>{shown.map(department => <tr key={department.id}>
            <th scope="row"><div className="catalogue-name"><span className="entity-icon"><Icon name="branches" size={19} /></span><strong>{department.name}</strong></div></th>
            <td data-label="Khoa">{department.facultyName}</td>
            <td className="workspace-num" data-label="Người dùng">{formatNumber(department.userCount)}</td>
          </tr>)}</tbody>
        </table>
      </div> : <p className="workspace-empty">{filterFacultyId ? 'Khoa này chưa có Bộ môn nào.' : 'Chưa nhận được dữ liệu Bộ môn từ nhà trường.'}</p>}
    </section>}
  </>;
}
