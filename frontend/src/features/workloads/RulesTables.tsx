import { nameNumber } from '../../shared/faculty-numbers';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { formatTime } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { describeSize, ruleGroups, sizeCode } from './rule-form';
import type { RuleField } from './rule-form';
import type { FacultyRule } from './workloads-api';

export function RulesTables({ rules }: { rules: readonly FacultyRule[] }) {
  return <div className="rule-groups">
    {ruleGroups.map(({ name, note, fields }) => <section className="workspace-panel" aria-label={name} key={name}>
      <div className="workspace-panel-header"><div><h2>{name}</h2><p>{note}</p></div></div>
      <table className="workspace-table workspace-stack-table rules-table">
        <thead><tr><th scope="col">Hệ số</th><th scope="col" className="workspace-num">Giá trị</th><th scope="col">Trạng thái</th></tr></thead>
        <tbody>{fields.map(field => <RuleRows key={field.code} field={field} rules={rules.filter(({ rule }) => rule.code === field.code)} />)}</tbody>
      </table>
    </section>)}
  </div>;
}

function RuleRows({ field: { code, unit }, rules }: { field: RuleField; rules: readonly FacultyRule[] }) {
  if (rules.length === 0) return <tr>
    <th scope="row">{nameNumber(code)}</th>
    <td data-label="Giá trị" className="workspace-num"><span className="workspace-muted">—</span></td>
    <td data-label="Trạng thái"><StatusBadge tone="neutral">{notConfigured}</StatusBadge></td>
  </tr>;
  return rules.map(({ rule, approvedAt, approvedBy }) => <tr key={rule.min ?? code}>
    <th scope="row">{nameNumber(code)}{code === sizeCode && <span className="rule-size">{describeSize(rule)}</span>}</th>
    <td data-label="Giá trị" className="workspace-num"><span><strong>{formatNumber(rule.value)}</strong>{unit === '%' ? unit : unit && ` ${unit}`}</span></td>
    <td data-label="Trạng thái">{approvedAt
      ? <div><StatusBadge tone="success">Đã duyệt</StatusBadge><span className="rule-approval">{approvedBy}, {formatTime(approvedAt)}</span></div>
      : <StatusBadge tone="warning">Chờ duyệt</StatusBadge>}</td>
  </tr>);
}
