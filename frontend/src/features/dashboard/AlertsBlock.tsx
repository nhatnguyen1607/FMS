import { AppLink } from '../../shared/AppLink';
import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { semesterName } from '../../shared/semesters';
import { StatusBadge } from '../../shared/StatusBadge';
import { BlockErrors, findFailed, isStillLoading } from './block-state';
import type { AlertKey } from './dashboard-access';
import { alertSpecs } from './dashboard-sources';
import { emptyAlertsText, summarizeNames } from './dashboard-words';
import { highFailureAlertView } from './high-failure-alert';
import type { HighFailureAlertView } from './high-failure-alert';
import type { DashboardData } from './use-dashboard-data';

type SimpleAlertKey = Exclude<AlertKey, 'high-failure'>;

const nameReaders: Record<SimpleAlertKey, (alerts: DashboardData['alerts']) => string[] | undefined> = {
  overloaded: alerts => alerts.overloaded.data?.items.map(({ person }) => person.name),
  'overdue-requests': alerts => alerts['overdue-requests'].data?.items.map(({ title, author }) => `${title} (${author.name})`),
  'overdue-plans': alerts => alerts['overdue-plans'].data?.items.map(({ plan }) => plan.departmentName),
  'overdue-councils': alerts => alerts['overdue-councils'].data?.items.map(({ name }) => name),
  'late-theses': alerts => alerts['late-theses'].data?.items.map(({ studentName, studentCode }) => nameWithCode(studentName, studentCode)),
  'broken-equipment': alerts => alerts['broken-equipment'].data?.items.map(({ equipment, room }) => `${equipment.name}, ${nameWithCode(room.name, room.code)}`),
  'rooms-with-broken-equipment': alerts => alerts['rooms-with-broken-equipment'].data?.items.map(({ name, code }) => nameWithCode(name, code)),
  'advised-warned': alerts => alerts['advised-warned'].data?.items.map(({ name, code }) => nameWithCode(name, code)),
};

/** Each reader sees the latest semester with results in their own scope, so the semester is named. */
function semesterOf(kind: SimpleAlertKey, alerts: DashboardData['alerts']): string {
  if (kind !== 'advised-warned') return '';
  const semester = alerts[kind].data?.semester;
  return semester ? `${semesterName(semester.code)} · ` : '';
}

function HighFailureAlertItem({ label, tone, alert, onOpen }: {
  label: string;
  tone: 'danger' | 'warning';
  alert: HighFailureAlertView;
  onOpen: (href: string) => void;
}) {
  return <div className={`dashboard-alert-item tone-${tone} dashboard-alert-card`}>
    <AppLink className="dashboard-alert-head dashboard-alert-all" href={alert.allHref} onFollow={() => onOpen(alert.allHref)}>
      <strong className="workspace-tabular">{formatNumber(alert.total)}</strong>
      <span className="dashboard-alert-title">{label}</span>
      {tone === 'danger' && <StatusBadge tone="danger">Khẩn</StatusBadge>}
    </AppLink>
    {alert.courses.length > 0 && <ul className="dashboard-alert-courses">
      {alert.courses.map(({ key, label: courseLabel, semesterLabel, href }) => (
        <li key={key}>
          <AppLink className="record-link dashboard-alert-course" href={href} onFollow={() => onOpen(href)}>
            {courseLabel}
            <span className="dashboard-alert-semester"> · {semesterLabel}</span>
          </AppLink>
        </li>
      ))}
    </ul>}
    {alert.remainingText && <span className="dashboard-alert-names">{alert.remainingText}</span>}
    {alert.semesterHint && <span className="dashboard-alert-names">{alert.semesterHint}</span>}
  </div>;
}

export function AlertsBlock({ data, onOpen }: { data: DashboardData; onOpen: (href: string) => void }) {
  const { blocks: { alerts: kinds }, ctx, alerts } = data;
  const sources = data.sourcesOf(kinds.map(kind => alerts[kind]), kinds.includes('overloaded'));
  const failed = findFailed(sources);
  const loading = sources.some(isStillLoading);
  const entries = kinds.map(kind => ({ kind, ...alertSpecs[kind], total: alerts[kind].data?.total ?? 0 }))
    .filter(({ total }) => total > 0)
    .sort((a, b) => Number(b.tone === 'danger') - Number(a.tone === 'danger'));

  return <section className="workspace-panel dashboard-block dashboard-alerts" aria-label="Cần xử lý" aria-busy={loading}>
    <div className="workspace-panel-header"><h2>Cần xử lý</h2></div>
    <BlockErrors failed={failed} />
    {entries.length > 0 && <ul className="dashboard-alert-list">
      {entries.map(({ kind, label, tone, total, openHref }) => {
        if (kind === 'high-failure') {
          const view = highFailureAlertView(alerts['high-failure'].data);
          if (!view) return null;
          return <li key={kind}><HighFailureAlertItem label={label} tone={tone} alert={view} onOpen={onOpen} /></li>;
        }
        const href = openHref(ctx);
        const names = `${semesterOf(kind, alerts)}${summarizeNames(nameReaders[kind](alerts) ?? [], total)}`;
        return <li key={kind}>
          <AppLink className={`dashboard-alert-item tone-${tone}`} href={href} onFollow={() => onOpen(href)}>
            <span className="dashboard-alert-head">
              <strong className="workspace-tabular">{formatNumber(total)}</strong>
              <span className="dashboard-alert-title">{label}</span>
              {tone === 'danger' && <StatusBadge tone="danger">Khẩn</StatusBadge>}
            </span>
            <span className="dashboard-alert-names">{names}</span>
          </AppLink>
        </li>;
      })}
    </ul>}
    {loading && <p className="workspace-loading" role="status">Đang tải dữ liệu…</p>}
    {!loading && entries.length === 0 && failed.length === 0 && <p className="workspace-empty">{emptyAlertsText}</p>}
  </section>;
}
