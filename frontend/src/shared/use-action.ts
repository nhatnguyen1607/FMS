import { useState } from 'react';
import { api, appRequest } from './api';

type Action<T = void> = {
  path: string;
  method: 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  success: string;
  onSuccess: (result: T) => void;
};

/** Sends one change at a time and holds the message about it. The message lives and dies with the screen that uses it. */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState('');
  const [error, setError] = useState('');

  async function run<T = void>({ path, method, body, success, onSuccess }: Action<T>) {
    setBusy(true);
    setNotice('');
    setError('');
    try {
      const result = await appRequest<T>(`${api}${path}`, method, body);
      setNotice(success);
      onSuccess(result);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể lưu thay đổi.');
    } finally { setBusy(false); }
  }

  return { busy, notice, error, run };
}
