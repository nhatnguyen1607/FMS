import { afterEach, expect, test, vi } from 'vitest';
import { keepLoadedData, readServerData, startRequest } from './server-data';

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

test('a failed reload keeps the loaded data, a failed new path does not', () => {
  const loaded = { path: '/lecturers/1', data: 'profile' };
  const failure = { data: null, error: 'Không thể tải dữ liệu.' };

  expect(keepLoadedData(loaded, '/lecturers/1', failure)).toEqual({ data: 'profile', error: failure.error });
  expect(keepLoadedData(loaded, '/lecturers/2', failure)).toEqual(failure);
  expect(keepLoadedData(loaded, '/lecturers/1', { data: 'newer', error: '' })).toEqual({ data: 'newer', error: '' });
});

test('returns no data when path is null and keeps previous data between two paths', () => {
  const state = { key: '0:/a', data: 'old', error: 'err' };
  expect(readServerData(null, state, '0:null')).toEqual({ data: null, error: '', loading: false });
  expect(readServerData('/b', state, '0:/b')).toEqual({ data: 'old', error: '', loading: true });
  expect(readServerData('/a', state, '0:/a')).toEqual({ data: 'old', error: 'err', loading: false });
});
