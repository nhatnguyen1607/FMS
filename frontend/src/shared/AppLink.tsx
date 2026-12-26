import type { MouseEvent, ReactNode } from 'react';

/** A real link that changes the screen without loading the page again. Opening it in a new tab still works. */
export function AppLink({ href, className, isCurrent, children, onFollow }: { href: string; className?: string; isCurrent?: boolean; children: ReactNode; onFollow: () => void }) {
  function follow(event: MouseEvent) {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    onFollow();
  }

  return <a href={href} className={className} aria-current={isCurrent ? 'page' : undefined} onClick={follow}>{children}</a>;
}
