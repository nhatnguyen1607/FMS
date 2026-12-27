import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { appRequest } from './api';
import { confirmLeaving, registerUnsavedChanges } from './unsaved-changes';
import { cancelUpload, leaveSavingMessage, leaveUploadMessage, readUpload } from './uploads';

class FakeRequest {
  static last: FakeRequest;
  upload: { onprogress?: (event: { loaded: number; total: number }) => void; onload?: () => void } = {};
  headers: Record<string, string> = {};
  status = 0;
  responseText = '';
  onload?: () => void;
  onerror?: () => void;
  onabort?: () => void;
  onloadend?: () => void;
  open = vi.fn();
  send = vi.fn();
  constructor() { FakeRequest.last = this; }
  setRequestHeader(name: string, value: string) { this.headers[name] = value; }
  abort() { this.onabort?.(); this.onloadend?.(); }
  answer(status: number, body = '') {
    Object.assign(this, { status, responseText: body });
    this.onload?.();
    this.onloadend?.();
  }
}

function sendFile() {
  const form = new FormData();
  form.append('file', new File(['x'], 'don.pdf'));
  return appRequest('/api/v1/requests', 'POST', form);
}

describe('sending a file', () => {
  const confirm = vi.fn<(message: string) => boolean>();
  let page: EventTarget;

  function closeTab(): boolean {
    const event = new Event('beforeunload', { cancelable: true });
    page.dispatchEvent(event);
    return event.defaultPrevented;
  }

  beforeEach(() => {
    confirm.mockReset();
    page = new EventTarget();
    vi.stubGlobal('window', Object.assign(page, { confirm }));
    vi.stubGlobal('XMLHttpRequest', FakeRequest);
  });
  afterEach(() => vi.unstubAllGlobals());

  test('tells how much has been sent and gives the answer of the server', async () => {
    const answer = sendFile();
    expect(FakeRequest.last.headers['X-FMS-Request']).toBe('1');
    FakeRequest.last.upload.onprogress?.({ loaded: 43, total: 100 });
    expect(readUpload()).toEqual({ percent: 43, isSent: false });
    expect(closeTab()).toBe(true);
    FakeRequest.last.upload.onload?.();
    expect(readUpload()).toEqual({ percent: 100, isSent: true });
    FakeRequest.last.answer(201, '{"id":"1"}');
    await expect(answer).resolves.toEqual({ id: '1' });
    expect(readUpload()).toBeNull();
    expect(closeTab()).toBe(false);
  });

  test('passes on a refusal and a lost connection', async () => {
    const refused = sendFile();
    FakeRequest.last.answer(400, '{"detail":"Tệp có virus."}');
    await expect(refused).rejects.toThrow('Tệp có virus.');
    const lost = sendFile();
    FakeRequest.last.onerror?.();
    FakeRequest.last.onloadend?.();
    await expect(lost).rejects.toThrow('Không kết nối được máy chủ');
  });

  test('rejects an invalid response status like a lost connection', async () => {
    const invalid = sendFile();
    FakeRequest.last.answer(0);
    await expect(invalid).rejects.toThrow('Không kết nối được máy chủ');
    expect(readUpload()).toBeNull();
  });

  test('is cancelled by the person', async () => {
    const answer = sendFile();
    cancelUpload();
    await expect(answer).rejects.toThrow('Chưa có gì được lưu');
    expect(readUpload()).toBeNull();
  });

  test('asks once before leaving and then gives up the upload', async () => {
    const release = registerUnsavedChanges();
    const answer = sendFile();
    confirm.mockReturnValueOnce(false).mockReturnValueOnce(true);
    expect(confirmLeaving()).toBe(false);
    expect(readUpload()).not.toBeNull();
    expect(confirmLeaving()).toBe(true);
    expect(confirm.mock.calls).toEqual([[leaveUploadMessage], [leaveUploadMessage]]);
    await expect(answer).rejects.toThrow('Đã hủy tải tệp lên');
    release();
  });

  test('is not cancelled once the server has the file', async () => {
    const answer = sendFile();
    FakeRequest.last.upload.onload?.();
    confirm.mockReturnValueOnce(true);
    expect(confirmLeaving()).toBe(true);
    expect(confirm).toHaveBeenCalledWith(leaveSavingMessage);
    FakeRequest.last.answer(204);
    await expect(answer).resolves.toBeUndefined();
  });
});
