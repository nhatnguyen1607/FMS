import { api, appRequest } from '../../shared/api';
import type { Assignment, Session } from '../../shared/session';
import { assignmentHeader } from '../../shared/tab-session';

const base = `${api}/auth`;

export const ssoUrl = `${base}/sso`;

export type ProfileAssignment = Assignment & {
  grantedAt: string;
  grantedBy: string | null;
};

export type UserProfile = {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  facultyName: string | null;
  departmentName: string | null;
  assignments: ProfileAssignment[];
};

export type SampleAccount = { code: string; name: string };
export type AuthOptions = { ssoEnabled: boolean; samples: SampleAccount[] };

export async function getSession(signal?: AbortSignal): Promise<Session | null> {
  const response = await fetch(`${base}/me`, { signal, cache: 'no-store', headers: assignmentHeader() });
  if (response.status === 401) return null;
  if (!response.ok) throw new Error('Could not load the session.');
  return response.json();
}

export async function getAuthOptions(signal?: AbortSignal): Promise<AuthOptions> {
  const response = await fetch(`${base}/options`, { signal, cache: 'no-store' });
  if (!response.ok) throw new Error('Could not load sign-in options.');
  return response.json();
}

export function signInSample(code: string) {
  return appRequest<Session>(`${base}/sample`, 'POST', { code });
}

export async function logout() {
  const response = await fetch(`${base}/logout`, { method: 'POST', headers: { 'X-FMS-Request': '1', ...assignmentHeader() } });
  if (!response.ok && response.status !== 401) throw new Error('Could not update the session.');
}

export function changeScope(assignmentId: string) {
  return appRequest<Session>(`${base}/scope`, 'POST', { assignmentId });
}

export function getProfile(signal?: AbortSignal): Promise<UserProfile> {
  return appRequest<UserProfile>(`${base}/profile`, 'GET', undefined, signal);
}
