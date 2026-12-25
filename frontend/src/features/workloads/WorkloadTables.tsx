import type { ReactNode } from 'react';
import { roleLabels } from '../../shared/roles';
import { Balance, Hours, MissingNumbers, WorkloadStateBadge } from './WorkloadParts';
import type { WorkloadRow } from './workloads-api';

function TableFrame({ children }: { children: ReactNode }) {
  return <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng giờ của giảng viên">
    <table className="workspace-table workspace-stack-table">{children}</table>
  </div>;
}

function PersonCell({ row: { person } }: { row: WorkloadRow }) {
  return <th scope="row">{person.name}<span className="person-detail">{[person.staffCode, person.department].filter(Boolean).join(' · ')}</span></th>;
}

function StateCell({ row }: { row: WorkloadRow }) {
  return <td data-label="Tình trạng"><div><WorkloadStateBadge state={row.state} /><MissingNumbers codes={row.missing} /></div></td>;
}

export function WorkloadsTable({ rows }: { rows: readonly WorkloadRow[] }) {
  return <TableFrame>
    <thead><tr>
      <th scope="col">{roleLabels.Lecturer}</th><th scope="col" className="workspace-num">Giảng dạy</th><th scope="col" className="workspace-num">Khóa luận</th>
      <th scope="col" className="workspace-num">Định mức dạy</th><th scope="col" className="workspace-num">Vượt hoặc thiếu</th>
      <th scope="col" className="workspace-num">Nghiên cứu</th><th scope="col">Tình trạng</th>
    </tr></thead>
    <tbody>{rows.map(row => <tr key={row.person.id}>
      <PersonCell row={row} />
      <td data-label="Giảng dạy" className="workspace-num"><Hours value={row.numbers?.teachingHours ?? null} /></td>
      <td data-label="Khóa luận" className="workspace-num"><Hours value={row.numbers?.thesisHours ?? null} /></td>
      <td data-label="Định mức dạy" className="workspace-num"><TeachingQuota row={row} /></td>
      <td data-label="Vượt hoặc thiếu" className="workspace-num"><Balance overtime={row.numbers?.overtimeHours ?? null} missing={row.missingHours} /></td>
      <td data-label="Nghiên cứu" className="workspace-num"><div><Hours value={row.numbers?.researchHours ?? null} /><span className="hours-quota">định mức <Hours value={row.numbers?.researchQuota ?? null} /></span></div></td>
      <StateCell row={row} />
    </tr>)}</tbody>
  </TableFrame>;
}

/** What is left of the quota after the reduction, because that is what the hours are compared with. */
function TeachingQuota({ row: { numbers } }: { row: WorkloadRow }) {
  if (numbers === null || numbers.teachingQuota === null || numbers.reductionHours === null) return <Hours value={null} />;
  return <div><Hours value={numbers.teachingQuota - numbers.reductionHours} />{numbers.reductionHours > 0 && <span className="hours-quota">đã giảm <Hours value={numbers.reductionHours} /></span>}</div>;
}

/** Without quotas: those are only for the person and the Dean. */
export function MissingHoursTable({ rows }: { rows: readonly WorkloadRow[] }) {
  return <TableFrame>
    <thead><tr><th scope="col">{roleLabels.Lecturer}</th><th scope="col" className="workspace-num">Giờ dạy còn thiếu</th><th scope="col">Tình trạng</th></tr></thead>
    <tbody>{rows.map(row => <tr key={row.person.id}>
      <PersonCell row={row} />
      <td data-label="Giờ dạy còn thiếu" className="workspace-num"><Hours value={row.missingHours} /></td>
      <StateCell row={row} />
    </tr>)}</tbody>
  </TableFrame>;
}
