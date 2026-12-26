import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { appRequest, fileAddress } from './api';
import { assignmentHeader, onExpiredSession, rememberAssignment, rememberReturnAddress, takeReturnAddress } from './tab-session';

beforeEach(() => {
  const stored = new Map<string, string>();
  vi.stubGlobal('window', Object.assign(new EventTarget(), {
    sessionStorage: {
      getItem: (key: string) => stored.get(key) ?? null,
      setItem: (key: string, value: string) => stored.set(key, value),
      removeItem: (key: string) => stored.delete(key),
    },
  }));
});

afterEach(() => vi.unstubAllGlobals());

it('sends the role of the tab with every request and file link', async () => {
  const send = vi.fn().mockResolvedValue(new Response('{}'));
  vi.stubGlobal('fetch', send);
  expect(fileAddress('/theses/1/draft')).toBe('/api/v1/theses/1/draft');
  rememberAssignment('a1');
  await appRequest('/api/v1/semesters', 'GET');
  expect(send.mock.calls[0][1]).toMatchObject({ headers: { 'X-FMS-Assignment': 'a1' } });
  expect(fileAddress('/theses/1/draft')).toBe('/api/v1/theses/1/draft?assignment=a1');
  rememberAssignment(null);
  expect(assignmentHeader()).toEqual({});
});

it('tells the page when the session is over', async () => {
  const listener = vi.fn();
  onExpiredSession(listener);
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 403 })));
  await expect(appRequest('/api/v1/semesters', 'GET')).rejects.toThrow();
  expect(listener).not.toHaveBeenCalled();
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })));
  await expect(appRequest('/api/v1/semesters', 'GET')).rejects.toThrow('Phiên đã hết hạn');
  expect(listener).toHaveBeenCalledOnce();
});

it('goes back once to the page that was asked for before the sign-in', () => {
  rememberReturnAddress('/theses?status=FAILED');
  rememberReturnAddress('/login?error=sso');
  rememberReturnAddress('/');
  expect(takeReturnAddress()).toBe('/theses?status=FAILED');
  expect(takeReturnAddress()).toBeNull();
});

it('never leaves the site', () => {
  for (const address of ['//example.com', '/\\example.com', 'https://example.com']) {
    rememberReturnAddress(address);
    expect(takeReturnAddress()).toBeNull();
  }
});
