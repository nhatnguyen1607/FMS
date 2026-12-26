import { afterEach, expect, it, vi } from 'vitest';
import { appRequest } from './api';

afterEach(() => vi.unstubAllGlobals());

it('explains a lost connection in Vietnamese', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')));
  await expect(appRequest('/api/v1/semesters', 'GET')).rejects.toThrow('Không kết nối được máy chủ. Hãy kiểm tra mạng rồi thử lại.');
});

it('keeps the error of a cancelled request', async () => {
  const cancelled = new DOMException('cancelled', 'AbortError');
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(cancelled));
  await expect(appRequest('/api/v1/semesters', 'GET')).rejects.toBe(cancelled);
});
