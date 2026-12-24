import { AppLink } from '../../shared/AppLink';
import { roleLabels } from '../../shared/roles';
import { WorkspaceUser } from '../../shared/WorkspaceFrame';
import { lecturerAddress } from './lecturer-address';
import { academicRankLabels, degreeLabels } from './lecturers-api';
import type { Lecturer } from './lecturers-api';
import { RoleBadges } from './RoleBadges';

function CellText({ value }: { value: string | null }) {
  return value ?? <span className="workspace-muted">—</span>;
}

export function LecturersTable({ lecturers, onOpen }: { lecturers: Lecturer[]; onOpen: (lecturerId: string) => void }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách giảng viên">
    <table className="workspace-table workspace-stack-table lecturers-table">
      <thead><tr>
        <th scope="col">{roleLabels.Lecturer}</th>
        <th scope="col">Khoa</th>
        <th scope="col">Bộ môn</th>
        <th scope="col">Học hàm</th>
        <th scope="col">Học vị</th>
        <th scope="col">Vai trò</th>
      </tr></thead>
      <tbody>{lecturers.map(lecturer => <tr key={lecturer.id}>
        <th scope="row">
          <WorkspaceUser name={lecturer.name} role={lecturer.email ?? lecturer.staffCode ?? undefined}
            nameLink={<AppLink href={lecturerAddress(lecturer.id)} onFollow={() => onOpen(lecturer.id)}>{lecturer.name}</AppLink>} />
        </th>
        <td data-label="Khoa"><CellLines values={lecturer.faculties} /></td>
        <td data-label="Bộ môn"><CellLines values={lecturer.departments} /></td>
        <td className="lecturer-title" data-label="Học hàm"><CellText value={lecturer.academicRank && academicRankLabels[lecturer.academicRank]} /></td>
        <td className="lecturer-title" data-label="Học vị"><CellText value={lecturer.degree && degreeLabels[lecturer.degree]} /></td>
        <td data-label="Vai trò"><RoleBadges roles={lecturer.roles} /></td>
      </tr>)}</tbody>
    </table>
  </div>;
}

function CellLines({ values }: { values: string[] }) {
  if (values.length === 0) return <CellText value={null} />;
  return <div>{values.map(value => <div className="lecturer-place" key={value}>{value}</div>)}</div>;
}
