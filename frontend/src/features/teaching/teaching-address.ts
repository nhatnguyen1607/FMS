export const plansAddress = '/teaching-plans';
export const coursesAddress = '/courses';
export const myTeachingAddress = '/my-teaching';

export type TeachingView = { area: 'plans'; planId: string | null } | { area: 'courses' } | { area: 'my-teaching' };

const planPattern = /^\/teaching-plans(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}))?\/?$/i;

export function teachingAddress(view: TeachingView): string {
  if (view.area === 'courses') return coursesAddress;
  if (view.area === 'my-teaching') return myTeachingAddress;
  return view.planId === null ? plansAddress : `${plansAddress}/${view.planId}`;
}

/** Null when the address is not about teaching. */
export function readTeachingAddress(pathname: string): TeachingView | null {
  if (pathname === coursesAddress) return { area: 'courses' };
  if (pathname === myTeachingAddress) return { area: 'my-teaching' };
  const match = planPattern.exec(pathname);
  if (match) return { area: 'plans', planId: match[1] ?? null };
  return pathname.startsWith(`${plansAddress}/`) ? { area: 'plans', planId: null } : null;
}
