import { formatNumber } from '../../shared/format-number';
import { listPath } from '../../shared/list-query';
import { roleLabels } from '../../shared/roles';
import { SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import type { Plan, PlanPage, PlanTotals } from './teaching-api';
import { PlanHours } from './TeachingParts';

const classesPerLecturer = ({ sections, unassigned, lecturers }: PlanTotals) => lecturers === 0 ? 0 : (sections - unassigned) / lecturers;
const oneDecimal = (value: number) => Math.round(value * 10) / 10;

/** Compares the plans of all departments in the same semester. */
export function LoadComparison({ plan }: { plan: Plan }) {
  const plans = useServerData<PlanPage>(listPath('/teaching-plans', { semesterId: plan.semesterId, facultyId: plan.facultyId }, 1, 100));
  if (!plans.data) return <SourceErrors sources={[plans]} />;
  const most = Math.max(1, ...plans.data.items.map(({ totals }) => classesPerLecturer(totals)));

  return <section className="workspace-panel load-comparison">
    <div className="workspace-panel-header"><div><h2>Tải giảng dạy giữa các Bộ môn</h2><p>Số lớp trung bình của mỗi giảng viên trong cùng học kỳ</p></div></div>
    <table className="workspace-table workspace-stack-table">
      <thead><tr>
        <th scope="col">Bộ môn</th><th scope="col">Lớp mỗi giảng viên</th><th scope="col" className="workspace-num">Số lớp</th>
        <th scope="col" className="workspace-num">{roleLabels.Lecturer}</th><th scope="col" className="workspace-num">Giờ quy đổi</th>
      </tr></thead>
      <tbody>{plans.data.items.map(({ plan: { id, departmentName }, totals }) => <tr key={id} className={id === plan.id ? 'is-current' : undefined}>
        <th scope="row">{departmentName}{id === plan.id && <span className="workspace-muted"> (đang xem)</span>}</th>
        <td data-label="Lớp mỗi giảng viên"><span className="load-bar">
          <span className="load-bar-track"><span style={{ width: `${classesPerLecturer(totals) / most * 100}%` }} /></span>
          <strong>{formatNumber(oneDecimal(classesPerLecturer(totals)))}</strong>
        </span></td>
        <td data-label="Số lớp" className="workspace-num">{formatNumber(totals.sections)}</td>
        <td data-label={roleLabels.Lecturer} className="workspace-num">{formatNumber(totals.lecturers)}</td>
        <td data-label="Giờ quy đổi" className="workspace-num"><PlanHours totals={totals} /></td>
      </tr>)}</tbody>
    </table>
  </section>;
}
