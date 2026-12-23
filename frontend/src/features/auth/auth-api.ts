import type { DashboardRole } from '../dashboard/dashboard-api';

const base = '/api/v1/auth';

export const ssoUrl = `${base}/sso`;

export type Assignment = {
  id: string;
  facultyId: string;
  facultyName: string;
  role: DashboardRole;
  department: string | null;
  portfolio: 'training' | 'research' | null;
};

export type Session = {
  id: string;
  name: string;
  email: string | null;
  roles: string[];
  isDemo: boolean;
  isSample: boolean;
  isSuperAdmin: boolean;
  assignments: Assignment[];
  activeAssignment: Assignment | null;
};

export type AuthOptions = { ssoEnabled: boolean; demoEnabled: boolean; passwordEnabled: boolean };
const errorMessages: Record<number, string> = {
  401: 'Phiên đã hết hạn. Hãy đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu.',
  429: 'Có quá nhiều lần thử. Hãy đợi một phút rồi thử lại.',
};

export async function getSession(signal?: AbortSignal): Promise<Session | null> {
  const response = await fetch(`${base}/me`, { signal, cache: 'no-store' });
  if (response.status === 401) return null;
  if (!response.ok) throw new Error('Could not load the session.');
  return response.json();
}

export async function getAuthOptions(signal?: AbortSignal): Promise<AuthOptions> {
  const response = await fetch(`${base}/options`, { signal, cache: 'no-store' });
  if (!response.ok) throw new Error('Could not load sign-in options.');
  return response.json();
}

export async function changeSession(action: 'demo' | 'logout') {
  const response = await fetch(`${base}/${action}`, { method: 'POST', headers: { 'X-FMS-Request': '1' } });
  if (!response.ok && !(action === 'logout' && response.status === 401)) throw new Error('Could not update the session.');
}

export async function appRequest<T>(path: string, method: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await fetch(path, {
    method, signal, cache: 'no-store',
    headers: { 'X-FMS-Request': '1', ...(body !== undefined && { 'Content-Type': 'application/json' }) },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    const message = problem?.detail ?? errorMessages[response.status] ?? 'Không thể thực hiện thao tác. Vui lòng thử lại.';
    throw new Error(message);
  }
  return response.status === 204 ? undefined as T : response.json();
}

export function signIn(login: string, password: string) {
  return appRequest<Session>(`${base}/login`, 'POST', { login, password });
}

export function changeScope(assignmentId: string) {
  return appRequest<Session>(`${base}/scope`, 'POST', { assignmentId });
}
