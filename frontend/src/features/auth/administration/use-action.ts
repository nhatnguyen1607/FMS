import { useState } from 'react';
import { appRequest } from '../auth-api';
import { api } from './administration-api';

type Action = {
  path: string;
  method: 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  success: string;
  onSuccess: () => void;
};

/** Sends one change at a time and holds the message about it. The message lives and dies with the screen that uses it. */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState('');
  const [error, setError] = useState('');

  async function run({ path, method, body, success, onSuccess }: Action) {
    setBusy(true);
    setNotice('');
    setError('');
    try {
      await appRequest(`${api}${path}`, method, body);
      setNotice(success);
      onSuccess();
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Không thể lưu thay đổi.');
    } finally { setBusy(false); }
  }

  return { busy, notice, error, run };
}
