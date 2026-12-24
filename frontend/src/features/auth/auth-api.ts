import type { Role } from '../../shared/roles';

const base = '/api/v1/auth';

export const ssoUrl = `${base}/sso`;

export type Portfolio = 'training' | 'research';

export const portfolioLabels: Record<Portfolio, string> = {
  training: 'Đào tạo',
  research: 'Nghiên cứu',
};

export type Assignment = {
  id: string;
  role: Role;
  facultyId: string | null;
  facultyName: string | null;
  departmentId: string | null;
  departmentName: string | null;
  portfolio: Portfolio | null;
};

export type Session = {
  id: string;
  name: string;
  email: string | null;
  assignments: Assignment[];
  activeAssignment: Assignment;
};

export type ProfileAssignment = Assignment & {
  grantedAt: string;
  grantedBy: string | null;
};

export type UserProfile = {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  googleLinked: boolean;
  createdAt: string;
  facultyName: string | null;
  departmentName: string | null;
  assignments: ProfileAssignment[];
};

export type SampleAccount = { code: string; name: string };
export type AuthOptions = { ssoEnabled: boolean; samples: SampleAccount[] };

const errorMessages: Record<number, string> = {
  401: 'Phiên đã hết hạn. Hãy đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu.',
  429: 'Có quá nhiều lần thử. Hãy đợi một phút rồi thử lại.',
};

export function formatAssignmentScope(assignment: Assignment): string {
  const baseScope = assignment.facultyName ?? 'Toàn trường';
  if (assignment.departmentName) return `${baseScope} · ${assignment.departmentName}`;
  if (assignment.portfolio) return `${baseScope} · ${portfolioLabels[assignment.portfolio]}`;
  return baseScope;
}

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

export function signInSample(code: string) {
  return appRequest<Session>(`${base}/sample`, 'POST', { code });
}

export async function logout() {
  const response = await fetch(`${base}/logout`, { method: 'POST', headers: { 'X-FMS-Request': '1' } });
  if (!response.ok && response.status !== 401) throw new Error('Could not update the session.');
}

export function changeScope(assignmentId: string) {
  return appRequest<Session>(`${base}/scope`, 'POST', { assignmentId });
}

export function getProfile(signal?: AbortSignal): Promise<UserProfile> {
  return appRequest<UserProfile>(`${base}/profile`, 'GET', undefined, signal);
}
