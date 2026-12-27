import type { CSSProperties, ReactNode } from 'react';
import { AppLink } from '../../shared/AppLink';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { roleLabels } from '../../shared/roles';
import { academicYearName } from '../../shared/semesters';
import { BlockErrors, findFailed } from './block-state';
import { departmentWorkloadHref, facultyRulesHref, incompleteWorkloadsHref, lacksAllHours } from './dashboard-sources';
import type { DashboardWorkloadDepartment, DashboardWorkloadPart } from './dashboard-sources';
import { hoursNotReady, hoursOwnerNote, noSemestersText, rulesLinkLabel } from './dashboard-words';
import type { DashboardData } from './use-dashboard-data';

const people = roleLabels.Lecturer.toLocaleLowerCase('vi-VN');
const bars = [{ kind: 'teaching', label: 'Giảng dạy' }, { kind: 'research', label: 'Nghiên cứu' }] as const;
const shortestScale = 120;

function Bar({ label, kind, part, scale }: { label: string; kind: 'teaching' | 'research'; part: DashboardWorkloadPart; scale: number }) {
  return <div className="dashboard-bar-row">
    <span className="dashboard-bar-label">{label}</span>
    <div className="dashboard-bar-track" aria-hidden="true">
      {part.percent !== null && <span className={`dashboard-bar-fill is-${kind}`} style={{ width: `${part.percent / scale * 100}%` }} />}
    </div>
    <span className={part.percent === null ? 'dashboard-bar-value workspace-muted' : 'dashboard-bar-value workspace-tabular'}>
      {part.percent === null ? notConfigured : `${formatNumber(part.percent)}%`}
    </span>
  </div>;
}

function Bars({ departments, year, onOpen }: { departments: DashboardWorkloadDepartment[]; year: string; onOpen: (href: string) => void }) {
  const highest = Math.max(shortestScale, ...departments.flatMap(({ teaching, research }) => [teaching.percent ?? 0, research.percent ?? 0]));
  const scale = Math.ceil(highest / 20) * 20;
  const incomplete = departments.reduce((sum, { teaching, research }) => sum + Math.max(teaching.incomplete, research.incomplete), 0);
  const incompleteHref = incompleteWorkloadsHref(year);

  return <div className="dashboard-block-body">
    <div className="dashboard-chart-rows" style={{ '--target-line': `${100 / scale * 100}%` } as CSSProperties}>
      {departments.map(department => {
        const { id, name, lecturers, short } = department;
        const href = id && departmentWorkloadHref(year, id);
        return <div className="dashboard-dept-group" key={id ?? 'none'}>
          <div className="dashboard-dept-head">
            {href ? <AppLink className="record-link" href={href} onFollow={() => onOpen(href)}>{name ?? ''}</AppLink> : <strong>Chưa thuộc Bộ môn</strong>}
            <span className="workspace-muted">{formatNumber(lecturers)} {people}{short > 0 && `, ${formatNumber(short)} thiếu giờ`}</span>
          </div>
          {bars.map(({ kind, label }) => <Bar key={kind} kind={kind} label={label} part={department[kind]} scale={scale} />)}
        </div>;
      })}
    </div>
    <p className="dashboard-chart-note workspace-muted">Vạch đứt là 100% định mức.</p>
    {incomplete > 0 && <p className="dashboard-chart-note workspace-muted">
      {formatNumber(incomplete)} {people} chưa đủ số liệu nên chưa được tính. {hoursOwnerNote}.{' '}
      <AppLink className="record-link" href={incompleteHref} onFollow={() => onOpen(incompleteHref)}>Xem còn thiếu gì</AppLink>
    </p>}
  </div>;
}

export function DepartmentHoursChart({ data, onOpen }: { data: DashboardData; onOpen: (href: string) => void }) {
  const { semesters, workloads, year } = data;
  const failed = findFailed([semesters, workloads]);
  const departments = workloads.data?.departments;

  let content: ReactNode = <p className="workspace-loading" role="status">Đang tải dữ liệu…</p>;
  if (failed.length > 0) content = <BlockErrors failed={failed} />;
  else if (semesters.data?.length === 0) content = <p className="workspace-empty">{noSemestersText}</p>;
  else if (departments?.length === 0) content = <p className="workspace-empty">Khoa chưa có {people} nào trong năm học này.</p>;
  else if (departments && lacksAllHours({ departments, faculty: null })) content = <div className="dashboard-block-body dashboard-not-ready">
    <p>{hoursNotReady}</p>
    <p className="workspace-muted">{hoursOwnerNote}.</p>
    <AppLink className="workspace-button" href={facultyRulesHref()} onFollow={() => onOpen(facultyRulesHref())}>Mở {rulesLinkLabel}</AppLink>
  </div>;
  else if (departments) content = <Bars departments={departments} year={year} onOpen={onOpen} />;

  return <section className="workspace-panel dashboard-block dashboard-chart" aria-label="Giờ theo Bộ môn">
    <div className="workspace-panel-header">
      <div>
        <h2>Giờ theo Bộ môn</h2>
        <p>So với định mức{year && `, năm học ${academicYearName(Number(year))}`}</p>
      </div>
    </div>
    {content}
  </section>;
}
