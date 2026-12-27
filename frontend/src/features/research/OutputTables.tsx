import type { ReactNode } from 'react';
import { academicYearName, formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { describeWaitingBadge } from './author-requests';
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
    <tbody>{outputs.map(output => {
      const waitingBadge = describeWaitingBadge(output);
      return <tr key={output.id}>
        <TitleCell output={output} onOpen={onOpen} />
        <td data-label="Loại">{categories[output.content.category]}</td>
        <td data-label="Năm học" className="output-year">{academicYearName(output.content.academicYear)}</td>
        <td data-label="Vai trò">{output.ownRole && authorRoles[output.ownRole]}</td>
        <td data-label="Trạng thái">
          <div className="badge-list">
            <OutputStatusBadge status={output.status} />
            {waitingBadge && <StatusBadge tone="warning">{waitingBadge}</StatusBadge>}
          </div>
        </td>
        <td data-label="Giờ của tôi" className="workspace-num"><Hours value={output.ownHours} /></td>
      </tr>;
    })}</tbody>
  </TableFrame>;
}

export function OutputsTable({ outputs, onOpen }: { outputs: readonly OutputSummary[]; onOpen: OpenView }) {
  return <TableFrame>
    <thead><tr>
      <th scope="col">Công trình</th><th scope="col">Loại</th><th scope="col">Năm học</th>
      <th scope="col">Tác giả đã liên kết</th><th scope="col">Kê khai lúc</th><th scope="col">Trạng thái</th>
    </tr></thead>
    <tbody>{outputs.map(output => {
      const waitingBadge = describeWaitingBadge(output);
      return <tr key={output.id}>
        <TitleCell output={output} onOpen={onOpen} />
        <td data-label="Loại">{categories[output.content.category]}</td>
        <td data-label="Năm học" className="output-year">{academicYearName(output.content.academicYear)}</td>
        <td data-label="Tác giả">{output.authors.join(', ')}</td>
        <td data-label="Kê khai lúc">{formatTime(output.declaredAt)}</td>
        <td data-label="Trạng thái">
          <div className="badge-list">
            <OutputStatusBadge status={output.status} />
            {waitingBadge && <StatusBadge tone="warning">{waitingBadge}</StatusBadge>}
          </div>
        </td>
      </tr>;
    })}</tbody>
  </TableFrame>;
}
