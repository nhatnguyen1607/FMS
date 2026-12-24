import type { ReactNode } from 'react';
import './StatusBadge.css';

export type BadgeTone = 'info' | 'research' | 'success' | 'warning' | 'danger' | 'neutral' | 'strong';

export function StatusBadge({ tone, children, className = '' }: {
  tone: BadgeTone;
  children: ReactNode;
  className?: string;
}) {
  return <span className={`status-badge tone-${tone}${className ? ` ${className}` : ''}`}>{children}</span>;
}
