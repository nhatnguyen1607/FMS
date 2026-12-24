import { useEffect, useState } from 'react';
import { appRequest } from '../auth-api';
import { api } from './administration-api';

type Answer<T> = { data: T | null; error: string };

export type ServerData<T> = Answer<T> & { loading: boolean; reload: () => void };

/** Loads a path and returns a function that cancels it. A cancelled request never answers. */
export function startRequest<T>(path: string, onAnswer: (answer: Answer<T>) => void): () => void {
  const controller = new AbortController();
  const answer = (next: Answer<T>) => {
    if (!controller.signal.aborted) onAnswer(next);
  };
  appRequest<T>(`${api}${path}`, 'GET', undefined, controller.signal).then(
    data => answer({ data, error: '' }),
    reason => answer({ data: null, error: reason instanceof Error ? reason.message : 'Không thể tải dữ liệu.' }),
  );
  return () => controller.abort();
}

/** Keeps the previous data while the next path loads, so the screen does not jump. */
export function useServerData<T>(path: string): ServerData<T> {
  const [reloadCount, setReloadCount] = useState(0);
  const [state, setState] = useState<Answer<T> & { key: string }>({ key: '', data: null, error: '' });
  const requestKey = `${reloadCount}:${path}`;
  const loading = state.key !== requestKey;

  useEffect(
    () => startRequest<T>(path, answer => setState({ key: requestKey, ...answer })),
    [path, requestKey],
  );

  return {
    data: state.data,
    error: loading ? '' : state.error,
    loading,
    reload: () => setReloadCount(count => count + 1),
  };
}
