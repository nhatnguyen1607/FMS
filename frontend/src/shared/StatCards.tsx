import { Icon } from './Icons';
import type { IconName } from './Icons';
import './StatCards.css';

export type StatTone = 'info' | 'success' | 'warning';
export type StatItem = {
  label: string;
  value: string;
  unit?: string;
  detail: string;
  icon: IconName;
  tone?: StatTone;
};

export function StatCards({ title, items, hideTitle = false }: {
  title: string;
  items: StatItem[];
  hideTitle?: boolean;
}) {
  return <section className="stat-cards" aria-label={title}>
    {!hideTitle && <h2>{title}</h2>}
    <dl className="stat-cards-list">
      {items.map(({ label, value, unit, detail, icon, tone = 'info' }) => <div className={`stat-card tone-${tone}`} key={label}>
        <dt><span className="stat-card-icon"><Icon name={icon} size={18} /></span><span>{label}</span></dt>
        <dd><strong>{value}</strong>{unit && <span>{unit}</span>}</dd>
        <dd className="stat-card-detail">{detail}</dd>
      </div>)}
    </dl>
  </section>;
}
