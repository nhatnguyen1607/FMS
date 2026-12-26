export const dashboardAddress = '/dashboard';
export const pendingSectionId = 'dashboard-pending';

export type DashboardView = { area: 'dashboard' };

export function readDashboardAddress(pathname: string): DashboardView | null {
  if (pathname === '/' || pathname === dashboardAddress || pathname === `${dashboardAddress}/`) {
    return { area: 'dashboard' };
  }
  return null;
}

/** Single builder for every dashboard address. Preserves empty string values so `semesterId=` stays explicit. */
export function buildDashboardLink(path: string, params?: Readonly<Record<string, string | null | undefined>>): string {
  if (!params) return path;
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === null || value === undefined) continue;
    search.set(key, value);
  }
  const query = search.toString();
  return query ? `${path}?${query}` : path;
}
