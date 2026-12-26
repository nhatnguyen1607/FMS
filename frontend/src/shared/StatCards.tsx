import type { ReactNode } from 'react';
import { AppLink } from './AppLink';
import { Icon } from './Icons';
import type { IconName } from './Icons';
import './StatCards.css';

export type StatTone = 'info' | 'success' | 'warning' | 'danger' | 'research';
export type StatItem = {
  key?: string;
  label: string;
  value: string;
  unit?: string;
  detail: ReactNode;
  icon: IconName;
  tone?: StatTone;
  href?: string;
  onFollow?: () => void;
  loading?: boolean;
  error?: string;
  onRetry?: () => void;
  extra?: ReactNode;
};

export function StatCards({ title, items, hideTitle = false, className }: {
  title: string;
  items: StatItem[];
  hideTitle?: boolean;
  className?: string;
}) {
  return <section className={className ? `stat-cards ${className}` : 'stat-cards'} aria-label={title}>
    {!hideTitle && <h2>{title}</h2>}
    <dl className="stat-cards-list">
      {items.map(({ key, label, value, unit, detail, icon, tone = 'info', href, onFollow, loading, error, onRetry, extra }) => {
        const isLink = Boolean(href) && !error;
        return <div className={`stat-card tone-${tone}${isLink ? ' is-link' : ''}`} key={key ?? label}>
          <dt>
            <span className="stat-card-icon"><Icon name={icon} size={18} /></span>
            {isLink && href
              ? (onFollow
                ? <AppLink className="stat-card-link" href={href} onFollow={onFollow}>{label}</AppLink>
                : <a className="stat-card-link" href={href}>{label}</a>)
              : <span>{label}</span>}
          </dt>
          {error ? (
            <dd className="stat-card-error" role="alert">
              <span>{error}</span>
              {onRetry && <button className="workspace-button" type="button" onClick={onRetry}>Thử lại</button>}
            </dd>
          ) : loading ? (
            <dd className="stat-card-loading" role="status" aria-busy="true">Đang tải…</dd>
          ) : <>
            <dd><strong>{value}</strong>{unit && <span>{unit}</span>}</dd>
            <dd className="stat-card-detail">{detail}</dd>
            {extra && <dd className="stat-card-extra">{extra}</dd>}
          </>}
        </div>;
      })}
    </dl>
  </section>;
}
