const addresses = { 'faculty-rules': '/faculty-rules', workloads: '/workloads', 'my-workload': '/my-workload' } as const;

type Area = keyof typeof addresses;
export type WorkloadsView = { [Name in Area]: { area: Name } }[Area];

export function workloadsAddress({ area }: WorkloadsView): string {
  return addresses[area];
}

/** Null when the address is not about yearly hours. */
export function readWorkloadsAddress(pathname: string): WorkloadsView | null {
  const areas = Object.keys(addresses) as Area[];
  const area = areas.find(name => pathname === addresses[name] || pathname === `${addresses[name]}/`);
  return area ? { area } : null;
}
