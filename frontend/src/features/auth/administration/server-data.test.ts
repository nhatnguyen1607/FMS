import { afterEach, expect, test, vi } from 'vitest';
import { startRequest } from './server-data';

afterEach(() => vi.unstubAllGlobals());

function stubFetch() {
  const answers = new Map<string, (response: Response) => void>();
  vi.stubGlobal('fetch', (path: string) => new Promise<Response>(resolve => answers.set(path, resolve)));
  return (path: string, body: unknown, status = 200) => answers.get(path)?.(Response.json(body, { status }));
}

const settled = () => new Promise(resolve => setTimeout(resolve));

test('an older answer that arrives late does not replace the newer one', async () => {
  const respond = stubFetch();
  const shown = vi.fn();

  const cancelOlder = startRequest('/users?search=a', shown);
  cancelOlder();
  startRequest('/users?search=an', shown);
  respond('/api/v1/users?search=an', 'newer');
  await settled();
  respond('/api/v1/users?search=a', 'older');
  await settled();

  expect(shown.mock.calls).toEqual([[{ data: 'newer', error: '' }]]);
});

test('a refused request answers with the message of the server', async () => {
  const respond = stubFetch();
  const shown = vi.fn();

  startRequest('/departments', shown);
  respond('/api/v1/departments', { detail: 'Bạn không có quyền xem Bộ môn.' }, 403);
  await settled();

  expect(shown.mock.calls).toEqual([[{ data: null, error: 'Bạn không có quyền xem Bộ môn.' }]]);
});
