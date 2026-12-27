import { afterEach, describe, expect, test, vi } from 'vitest';
import { runSingleAction } from './use-action';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

function createView() {
  return {
    setBusy: vi.fn<(busy: boolean) => void>(),
    setNotice: vi.fn<(notice: string) => void>(),
    setError: vi.fn<(error: string) => void>(),
  };
}

describe('runSingleAction', () => {
  test('ignores a second call while the first is still running', async () => {
    let resolveFirst!: (response: Response) => void;
    const fetchMock = vi.fn().mockReturnValue(new Promise<Response>(resolve => { resolveFirst = resolve; }));
    vi.stubGlobal('fetch', fetchMock);
    const running = { current: false };
    const view = createView();
    const onSuccess = vi.fn();

    const first = runSingleAction<{ granted: number }>(running, view, {
      path: '/users/lecturer-roles',
      method: 'POST',
      success: result => `Đã cấp ${result.granted} người.`,
      onSuccess,
    });
    const second = await runSingleAction(running, view, {
      path: '/users/lecturer-roles',
      method: 'POST',
      success: 'Lần hai',
      onSuccess,
    });

    expect(second).toBe(false);
    expect(fetchMock).toHaveBeenCalledTimes(1);

    resolveFirst(Response.json({ granted: 7 }));
    expect(await first).toBe(true);
    expect(running.current).toBe(false);
    expect(view.setNotice).toHaveBeenLastCalledWith('Đã cấp 7 người.');
    expect(onSuccess).toHaveBeenCalledWith({ granted: 7 });
    expect(view.setBusy).toHaveBeenLastCalledWith(false);
  });

  test('runs again after an error and supports a plain success message', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(Response.json({ detail: 'Lỗi lưu.' }, { status: 400 }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }));
    vi.stubGlobal('fetch', fetchMock);
    const running = { current: false };
    const view = createView();

    const failed = await runSingleAction(running, view, {
      path: '/items/1',
      method: 'DELETE',
      success: 'Đã xóa.',
      onSuccess: vi.fn(),
    });
    expect(failed).toBe(false);
    expect(view.setError).toHaveBeenLastCalledWith('Lỗi lưu.');
    expect(running.current).toBe(false);

    const retried = await runSingleAction(running, view, {
      path: '/items/1',
      method: 'DELETE',
      success: 'Đã xóa.',
      onSuccess: vi.fn(),
    });
    expect(retried).toBe(true);
    expect(view.setNotice).toHaveBeenLastCalledWith('Đã xóa.');
  });
});
