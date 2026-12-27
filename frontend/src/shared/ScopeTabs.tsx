import { AppLink } from './AppLink';

export type ScopeTab = { label: string; href: string; isCurrent: boolean; onOpen: () => void };

/** Switches between the records of the unit and those of the person. Both are screens with an address of their own. */
export function ScopeTabs({ label, tabs }: { label: string; tabs: readonly ScopeTab[] }) {
  return <nav className="scope-tabs" aria-label={label}>
    {tabs.map(tab => <AppLink key={tab.href} href={tab.href} isCurrent={tab.isCurrent} onFollow={tab.onOpen}>{tab.label}</AppLink>)}
  </nav>;
}
