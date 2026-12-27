import { api, explainLostConnection } from './api';
import { assignmentHeader, reportExpiredSession } from './tab-session';

const errorMessages: Record<number, string> = {
  401: 'Phiên đã hết hạn. Hãy đăng nhập lại.',
  403: 'Bạn không có quyền thực hiện thao tác này.',
  404: 'Không tìm thấy dữ liệu.',
  409: 'Có hơn 20.000 dòng. Hãy lọc bớt rồi xuất lại.',
  429: 'Có quá nhiều lần thử. Hãy đợi một phút rồi thử lại.',
};

function stripPath(name: string): string {
  return name.split(/[\\/]/).pop()?.trim() ?? '';
}

/** Reads the download file name from a Content-Disposition header, preferring RFC 5987 UTF-8 encoding. */
export function parseDownloadName(header: string | null, fallback: string): string {
  if (!header) return fallback;
  const extended = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(header);
  if (extended) {
    try {
      const decoded = stripPath(decodeURIComponent(extended[1].trim()));
      if (decoded) return decoded;
    } catch {
      // Fall through to plain filename when percent-encoding is malformed.
    }
  }
  const plain = /filename\s*=\s*(?:"([^"]*)"|([^;]+))/i.exec(header);
  const candidate = stripPath(plain?.[1] ?? plain?.[2] ?? '');
  return candidate || fallback;
}

/** Downloads an Excel file from the API and saves it under the name sent by the server. */
export async function downloadExcel(path: string, fallbackName: string, signal: AbortSignal): Promise<string> {
  const response = await fetch(`${api}${path}`, {
    method: 'GET',
    cache: 'no-store',
    headers: { 'X-FMS-Request': '1', ...assignmentHeader() },
    signal,
  }).catch(explainLostConnection);
  if (!response.ok) {
    if (response.status === 401) reportExpiredSession();
    const problem = await response.json().catch(() => null) as { detail?: string } | null;
    const message = problem?.detail ?? errorMessages[response.status] ?? 'Không thể xuất tệp Excel. Vui lòng thử lại.';
    throw new Error(message);
  }
  const fileName = parseDownloadName(response.headers.get('Content-Disposition'), fallbackName);
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
  return fileName;
}

type ExportView = {
  setExporting: (busy: boolean) => void;
  setError: (error: string) => void;
};

/** Runs one Excel export at a time and ignores errors caused by aborting the request. */
export async function runExport(
  active: { current: AbortController | null },
  path: string,
  fallbackName: string,
  view: ExportView,
): Promise<boolean> {
  if (active.current) return false;
  const controller = new AbortController();
  active.current = controller;
  view.setExporting(true);
  view.setError('');
  try {
    await downloadExcel(path, fallbackName, controller.signal);
    return true;
  } catch (reason) {
    if (!controller.signal.aborted) {
      view.setError(reason instanceof Error ? reason.message : 'Không thể xuất tệp Excel. Vui lòng thử lại.');
    }
    return false;
  } finally {
    if (active.current === controller) active.current = null;
    view.setExporting(false);
  }
}
