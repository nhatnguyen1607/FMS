import { useId } from 'react';
import type { ReactNode, RefObject } from 'react';
import { Icon } from '../../shared/Icons';
import type { IconName } from '../../shared/Icons';

type SectionProps = {
  ref?: RefObject<HTMLElement | null>;
  heading: string;
  icon: IconName;
  count?: number;
  /** The button that opens the form of this section. */
  action?: ReactNode;
  className?: string;
  children: ReactNode;
};

/** One titled panel of the profile. It takes the focus when its form closes. */
export function ProfileSection({ ref, heading, icon, count, action, className = '', children }: SectionProps) {
  const headingId = useId();
  return <section ref={ref} tabIndex={-1} className={`workspace-panel lecturer-section ${className}`} aria-labelledby={headingId}>
    <div className="workspace-panel-header">
      <h2 id={headingId}>
        <span className="entity-icon"><Icon name={icon} size={19} /></span>
        {heading}
        {count !== undefined && <span className="workspace-count">{count}</span>}
      </h2>
      {action}
    </div>
    {children}
  </section>;
}
