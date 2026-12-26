import { formatNumber } from './format-number';
import { Icon } from './Icons';
import type { IconName } from './Icons';
import './StatusStrip.css';

export type StripGroup = { key: string; label: string; amount: number; pressed: boolean; onChoose: () => void };
export type StripAlert = StripGroup & { icon: IconName; tone: 'warning' | 'danger' };

/** The way of all records at a glance: stations on one line, then what needs attention. Every part filters the list below. */
export function StatusStrip({ label, stations, alerts = [] }: { label: string; stations: readonly StripGroup[]; alerts?: readonly StripAlert[] }) {
  return <section className={`status-strip workspace-panel${alerts.length === 0 ? ' without-alerts' : ''}`} aria-label={label}>
    <ol>
      {stations.map(({ key, label: name, amount, pressed, onChoose }) => <li key={key}>
        <button type="button" aria-pressed={pressed} onClick={onChoose}>
          <strong>{formatNumber(amount)}</strong><span>{name}</span>
        </button>
      </li>)}
    </ol>
    {alerts.length > 0 && <div className="status-alerts">
      {alerts.map(({ key, label: name, amount, pressed, onChoose, icon, tone }) =>
        <button type="button" key={key} className={amount > 0 ? `tone-${tone}` : ''} aria-pressed={pressed} onClick={onChoose}>
          <Icon name={icon} size={18} /><span>{name}</span><strong>{formatNumber(amount)}</strong>
        </button>)}
    </div>}
  </section>;
}
