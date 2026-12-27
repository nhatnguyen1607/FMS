import { useRef, useState } from 'react';
import { api, appRequest } from './api';

type Action<T = void> = {
  path: string;
  method: 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  success: string | ((result: T) => string);
  onSuccess: (result: T) => void;
};

type ActionView = {
  setBusy: (busy: boolean) => void;
  setNotice: (notice: string) => void;
  setError: (error: string) => void;
};

/** Ignores a second call while one request is still running, including before the next render. */
export async function runSingleAction<T = void>(
  running: { current: boolean },
  view: ActionView,
  { path, method, body, success, onSuccess }: Action<T>,
): Promise<boolean> {
  if (running.current) return false;
  running.current = true;
  view.setBusy(true);
  view.setNotice('');
  view.setError('');
  try {
    const result = await appRequest<T>(`${api}${path}`, method, body);
    view.setNotice(typeof success === 'function' ? success(result) : success);
    onSuccess(result);
    return true;
  } catch (reason) {
    view.setError(reason instanceof Error ? reason.message : 'Không thể lưu thay đổi.');
    return false;
  } finally {
    running.current = false;
    view.setBusy(false);
  }
}

/** Sends one change at a time and holds the message about it. The message lives and dies with the screen that uses it. */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState('');
  const [error, setError] = useState('');
  const running = useRef(false);

  function run<T = void>(action: Action<T>) {
    return runSingleAction(running, { setBusy, setNotice, setError }, action);
  }

  return { busy, notice, error, run };
}
