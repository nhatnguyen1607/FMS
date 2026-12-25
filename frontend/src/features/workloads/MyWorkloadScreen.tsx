import { useState } from 'react';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { formatTime } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { YearFilter } from '../../shared/YearFilter';
import { NoYears } from './NoYears';
import { useYears } from './use-years';
import { Balance, Hours, MissingNumbers, WorkloadStateBadge } from './WorkloadParts';
import { parts } from './workloads-api';
import type { OwnItem, OwnWorkload, WorkloadPart } from './workloads-api';

const emptyParts: Record<WorkloadPart, string> = {
  TEACHING: 'Chưa có lớp nào trong bản phân công đã duyệt.',
  THESIS: 'Chưa có khóa luận nào bạn hướng dẫn đã bảo vệ.',
  RESEARCH: 'Chưa có công trình nào đã duyệt.',
};

export function MyWorkloadScreen() {
  const { semesters, years, currentYear } = useYears();
  const [chosenYear, setChosenYear] = useState('');
  const year = chosenYear || currentYear;
  const own = useServerData<OwnWorkload>(year ? `/my-workload?academicYear=${year}` : null);

  return <>
    <SourceErrors sources={[semesters, own]} />
    {semesters.data && years.length === 0 && <NoYears />}
    {years.length > 0 && <div className="workspace-toolbar rules-toolbar" role="group" aria-label="Chọn năm học">
      <div className="workspace-filters"><YearFilter years={years} value={year} onChange={setChosenYear} /></div>
    </div>}
    {own.data && <div aria-busy={own.loading}>
      {own.data.closedAt && <p className="workspace-notice tone-success rules-notice">{`Năm học này đã chốt lúc ${formatTime(own.data.closedAt)}. Các số không thay đổi nữa.`}</p>}
      <Totals workload={own.data} />
      {(Object.keys(parts) as WorkloadPart[]).map(part => <PartPanel key={part} part={part} items={own.data!.items.filter(item => item.part === part)} />)}
    </div>}
    {!own.data && years.length > 0 && own.error === '' && <LoadingPanel />}
  </>;
}

function Totals({ workload: { numbers, missingHours, missing, state } }: { workload: OwnWorkload }) {
  return <div className="hours-totals">
    <section className="workspace-panel" aria-label="Giảng dạy và khóa luận">
      <div className="workspace-panel-header"><h2>Giảng dạy và khóa luận</h2><WorkloadStateBadge state={state} /></div>
      <dl className="hours-sum">
        <div><dt>Giờ giảng dạy</dt><dd><Hours value={numbers.teachingHours} /></dd></div>
        <div><dt>Giờ hướng dẫn khóa luận</dt><dd><Hours value={numbers.thesisHours} /></dd></div>
        <div><dt>Định mức giảng dạy</dt><dd><Hours value={numbers.teachingQuota} /></dd></div>
        <div><dt>Giờ được giảm</dt><dd><Hours value={numbers.reductionHours} /></dd></div>
        <div className="is-total"><dt>So với định mức sau giảm</dt><dd><Balance overtime={numbers.overtimeHours} missing={missingHours} /></dd></div>
      </dl>
    </section>
    <section className="workspace-panel" aria-label="Nghiên cứu">
      <div className="workspace-panel-header"><h2>Nghiên cứu</h2></div>
      <dl className="hours-sum">
        <div><dt>Giờ nghiên cứu</dt><dd><Hours value={numbers.researchHours} /></dd></div>
        <div><dt>Định mức nghiên cứu</dt><dd><Hours value={numbers.researchQuota} /></dd></div>
      </dl>
      <p className="workspace-hint hours-remark">Giờ nghiên cứu so với định mức riêng, phần dư không bù cho giờ giảng dạy.</p>
    </section>
    {missing.length > 0 && <p className="workspace-notice tone-warning"><MissingNumbers codes={missing} />. Phần giờ phụ thuộc các số này chưa tính được.</p>}
  </div>;
}

function PartPanel({ part, items }: { part: WorkloadPart; items: readonly OwnItem[] }) {
  return <section className="workspace-panel hours-part" aria-label={parts[part]}>
    <div className="workspace-panel-header"><h2>{parts[part]}</h2></div>
    {items.length > 0
      ? <table className="workspace-table workspace-stack-table">
        <thead><tr><th scope="col">Nội dung</th><th scope="col">Chi tiết</th><th scope="col" className="workspace-num">Giờ</th></tr></thead>
        <tbody>{items.map(item => <tr key={item.recordId}>
          <th scope="row">{item.title}</th>
          <td data-label="Chi tiết">{item.detail}</td>
          <td data-label="Giờ" className="workspace-num"><Hours value={item.hours} /></td>
        </tr>)}</tbody>
      </table>
      : <p className="workspace-empty">{emptyParts[part]}</p>}
  </section>;
}
