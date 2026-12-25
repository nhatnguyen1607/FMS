export const api = '/api/v1';

const errorMessages: Record<number, string> = {
  401: 'Phiên đã hết hạn. Hãy đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu.',
  429: 'Có quá nhiều lần thử. Hãy đợi một phút rồi thử lại.',
};

/** The browser adds the content type of a form itself, because it holds the boundary between the parts. */
function readContent(body: unknown): { headers: Record<string, string>; body?: BodyInit } {
  if (body === undefined) return { headers: {} };
  return body instanceof FormData ? { headers: {}, body } : { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) };
}

export async function appRequest<T>(path: string, method: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const content = readContent(body);
  const response = await fetch(path, {
    method, signal, cache: 'no-store',
    headers: { 'X-FMS-Request': '1', ...content.headers },
    body: content.body,
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    const message = problem?.detail ?? errorMessages[response.status] ?? 'Không thể thực hiện thao tác. Vui lòng thử lại.';
    throw new Error(message);
  }
  return response.status === 204 ? undefined as T : response.json();
}
