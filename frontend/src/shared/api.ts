import { assignmentHeader, reportExpiredSession, withAssignment } from './tab-session';
import { sendUpload } from './uploads';

export const api = '/api/v1';

const errorMessages: Record<number, string> = {
  401: 'Phiên đã hết hạn. Hãy đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu.',
  429: 'Có quá nhiều lần thử. Hãy đợi một phút rồi thử lại.',
};

/** The address of a file that a link opens. */
export function fileAddress(path: string): string {
  return withAssignment(`${api}${path}`);
}

/** The browser adds the content type of a form itself, because it holds the boundary between the parts. */
function readContent(body: unknown): { headers: Record<string, string>; body?: BodyInit } {
  if (body === undefined) return { headers: {} };
  return body instanceof FormData ? { headers: {}, body } : { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) };
}

function hasFile(body: unknown): body is FormData {
  return body instanceof FormData && [...body.values()].some(value => value instanceof File);
}

/** The browser reports a lost connection as a TypeError in English. A cancelled request keeps its own error. */
export function explainLostConnection(reason: unknown): never {
  if (reason instanceof TypeError) throw new Error('Không kết nối được máy chủ. Hãy kiểm tra mạng rồi thử lại.', { cause: reason });
  throw reason;
}

export async function appRequest<T>(path: string, method: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const content = readContent(body);
  const headers = { 'X-FMS-Request': '1', ...assignmentHeader(), ...content.headers };
  const sending = hasFile(body) ? sendUpload(path, method, headers, body) : fetch(path, { method, signal, cache: 'no-store', headers, body: content.body });
  const response = await sending.catch(explainLostConnection);
  if (!response.ok) {
    if (response.status === 401) reportExpiredSession();
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    const message = problem?.detail ?? errorMessages[response.status] ?? 'Không thể thực hiện thao tác. Vui lòng thử lại.';
    throw new Error(message);
  }
  return response.status === 204 ? undefined as T : response.json();
}
