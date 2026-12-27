/** `isSent` means that the server has the whole file and is still checking and saving it, so it is too late to cancel. */
export type Upload = { percent: number; isSent: boolean };

const cancelledMessage = 'Đã hủy tải tệp lên. Chưa có gì được lưu.';
export const leaveUploadMessage = 'Tệp đang được tải lên. Nếu rời đi, việc tải bị hủy và chưa có gì được lưu. Bạn có muốn rời đi không?';
export const leaveSavingMessage = 'Tệp đã tải lên và đang được lưu. Nếu rời đi, bạn sẽ không thấy kết quả ở đây. Bạn có muốn rời đi không?';

let running: { upload: Upload; request: XMLHttpRequest } | null = null;
const listeners = new Set<() => void>();

function show(next: typeof running) {
  running = next;
  listeners.forEach(listener => listener());
}

export function subscribeUpload(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export const readUpload = (): Upload | null => running?.upload ?? null;

export function cancelUpload() {
  if (running && !running.upload.isSent) running.request.abort();
}

/** Asks only while a file is on its way. A person who leaves then gives up the upload. */
export function confirmLeavingUpload(): boolean {
  if (!running) return true;
  if (!window.confirm(running.upload.isSent ? leaveSavingMessage : leaveUploadMessage)) return false;
  cancelUpload();
  return true;
}

function keepTabOpen(event: BeforeUnloadEvent) {
  event.preventDefault();
}

/** Sends a form with a file. `fetch` cannot tell how much of it has been sent. */
export function sendUpload(path: string, method: string, headers: Record<string, string>, form: FormData): Promise<Response> {
  return new Promise<Response>((resolve, reject) => {
    const request = new XMLHttpRequest();
    const report = (upload: Upload) => show({ upload, request });
    request.open(method, path);
    for (const [name, value] of Object.entries(headers)) request.setRequestHeader(name, value);
    request.upload.onprogress = ({ loaded, total }) => report({ percent: total > 0 ? Math.floor(loaded / total * 100) : 0, isSent: false });
    request.upload.onload = () => report({ percent: 100, isSent: true });
    request.onload = () => {
      try {
        resolve(new Response(request.status === 204 ? null : request.responseText, { status: request.status }));
      } catch {
        reject(new TypeError('The upload lost its connection'));
      }
    };
    request.onerror = () => reject(new TypeError('The upload lost its connection'));
    request.onabort = () => reject(new Error(cancelledMessage));
    request.onloadend = () => {
      window.removeEventListener('beforeunload', keepTabOpen);
      if (running?.request === request) show(null);
    };
    window.addEventListener('beforeunload', keepTabOpen);
    report({ percent: 0, isSent: false });
    request.send(form);
  });
}
