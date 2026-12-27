import type { ReactNode } from 'react';
import { academicYearName, formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { authorRoles, categories } from './research-api';
import type { OutputSummary } from './research-api';
import { Hours, OutputLink, OutputStatusBadge } from './ResearchParts';
import type { OpenView } from './ResearchParts';

function TableFrame({ children }: { children: ReactNode }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng danh sách công trình">
    <table className="workspace-table workspace-stack-table research-table">{children}</table>
  </div>;
}

function TitleCell({ output: { id, content }, onOpen }: { output: OutputSummary; onOpen: OpenView }) {
  return <th scope="row">
    <OutputLink id={id} onOpen={onOpen}>{content.title}</OutputLink>
    {content.doiOrCode && <span className="output-code">{content.doiOrCode}</span>}
  </th>;
}

export function OwnOutputsTable({ outputs, onOpen }: { outputs: readonly OutputSummary[]; onOpen: OpenView }) {
  return <TableFrame>
    <thead><tr>
      <th scope="col">Công trình</th><th scope="col">Loại</th><th scope="col">Năm học</th><th scope="col">Vai trò</th>
      <th scope="col">Trạng thái</th><th scope="col" className="workspace-num">Giờ của tôi</th>
    </tr></thead>
    <tbody>{outputs.map(output => <tr key={output.id}>
      <TitleCell output={output} onOpen={onOpen} />
      <td data-label="Loại">{categories[output.content.category]}</td>
      <td data-label="Năm học" className="output-year">{academicYearName(output.content.academicYear)}</td>
      <td data-label="Vai trò">{output.ownRole && authorRoles[output.ownRole]}</td>
      <td data-label="Trạng thái"><OutputStatusBadge status={output.status} /></td>
      <td data-label="Giờ của tôi" className="workspace-num"><Hours value={output.ownHours} /></td>
    </tr>)}</tbody>
  </TableFrame>;
}

export function OutputsTable({ outputs, showFaculty, onOpen }: { outputs: readonly OutputSummary[]; showFaculty: boolean; onOpen: OpenView }) {
  return <TableFrame>
    <thead><tr>
      <th scope="col">Công trình</th><th scope="col">Loại</th><th scope="col">Năm học</th>{showFaculty && <th scope="col">Khoa</th>}
      <th scope="col">Tác giả đã liên kết</th><th scope="col">Kê khai lúc</th><th scope="col">Trạng thái</th>
    </tr></thead>
    <tbody>{outputs.map(output => <tr key={output.id}>
      <TitleCell output={output} onOpen={onOpen} />
      <td data-label="Loại">{categories[output.content.category]}</td>
      <td data-label="Năm học" className="output-year">{academicYearName(output.content.academicYear)}</td>
      {showFaculty && <td data-label="Khoa">{output.facultyName ?? <span className="workspace-muted">—</span>}</td>}
      <td data-label="Tác giả">{output.authors.join(', ')}</td>
      <td data-label="Kê khai lúc">{formatTime(output.declaredAt)}</td>
      <td data-label="Trạng thái">
        <div className="badge-list">
          <OutputStatusBadge status={output.status} />
          {output.mayDecide && <StatusBadge tone="warning">{output.status === 'PENDING' ? 'Chờ bạn kiểm tra' : 'Chờ bạn duyệt'}</StatusBadge>}
        </div>
      </td>
    </tr>)}</tbody>
  </TableFrame>;
}
