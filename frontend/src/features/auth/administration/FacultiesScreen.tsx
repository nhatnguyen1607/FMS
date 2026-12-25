import { formatNumber } from '../../../shared/format-number';
import { Icon } from '../../../shared/Icons';
import { LoadingPanel, SourceErrors } from '../../../shared/ScreenMessages';
import { useServerData } from '../../../shared/server-data';
import { StatCards } from '../../../shared/StatCards';
import type { StatItem } from '../../../shared/StatCards';
import type { AccountPage, Faculty } from './administration-api';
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

  const sources = [faculties, people, unassigned];
  const firstLoad = sources.some(source => source.loading && !source.data);

  return <>
    <SourceErrors sources={sources} />
    {firstLoad && <LoadingPanel />}
    {!firstLoad && faculties.data && <>
      <StatCards title="Tổng quan quản trị" hideTitle items={describeTotals(faculties.data.length, people.data?.total, unassigned.data?.total)} />
      <section className="workspace-panel" aria-label="Danh sách Khoa" aria-busy={faculties.loading}>
        <div className="workspace-panel-header"><h2>Danh sách Khoa <span className="workspace-count">{formatNumber(faculties.data.length)}</span></h2></div>
        {faculties.data.length ? <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách Khoa">
          <table className="workspace-table admin-catalogue-table">
            <thead><tr>
              <th scope="col">Khoa</th>
              <th scope="col" className="workspace-num">Bộ môn</th>
              <th scope="col" className="workspace-num">Người dùng</th>
            </tr></thead>
            <tbody>{faculties.data.map(faculty => <tr key={faculty.id}>
              <th scope="row"><div className="catalogue-name"><span className="entity-icon"><Icon name="building" size={19} /></span><strong>{faculty.name}</strong></div></th>
              <td className="workspace-num" data-label="Bộ môn">{formatNumber(faculty.departmentCount)}</td>
              <td className="workspace-num" data-label="Người dùng">{formatNumber(faculty.userCount)}</td>
            </tr>)}</tbody>
          </table>
        </div> : <p className="workspace-empty">Chưa nhận được dữ liệu Khoa từ nhà trường.</p>}
      </section>
    </>}
  </>;
}
