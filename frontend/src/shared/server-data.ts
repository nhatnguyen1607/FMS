import { useEffect, useState } from 'react';
import { api, appRequest } from './api';

type Answer<T> = { data: T | null; error: string };
type Loaded<T> = Answer<T> & { path: string | null; key: string };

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

/** A failed reload keeps the data on screen, so open forms and what was typed in them stay. */
export function keepLoadedData<T>(previous: Pick<Loaded<T>, 'path' | 'data'>, path: string, answer: Answer<T>): Answer<T> {
  return answer.error && previous.path === path ? { data: previous.data, error: answer.error } : answer;
}

/** Reads the visible result for a path. Without a path no data is returned; between two paths the old data stays. */
export function readServerData<T>(
  path: string | null,
  state: Pick<Loaded<T>, 'key' | 'data' | 'error'>,
  requestKey: string,
): { data: T | null; error: string; loading: boolean } {
  if (path === null) return { data: null, error: '', loading: false };
  const loading = state.key !== requestKey;
  return { data: state.data, error: loading ? '' : state.error, loading };
}

/** Keeps the previous data while the next path loads, so the screen does not jump. Without a path nothing is loaded. */
export function useServerData<T>(path: string | null): ServerData<T> {
  const [reloadCount, setReloadCount] = useState(0);
  const [state, setState] = useState<Loaded<T>>({ path: null, key: '', data: null, error: '' });
  if (path === null && state.path !== null) {
    setState({ path: null, key: '', data: null, error: '' });
  }
  const requestKey = `${reloadCount}:${path}`;

  useEffect(
    () => path === null ? undefined : startRequest<T>(path, answer =>
      setState(previous => ({ path, key: requestKey, ...keepLoadedData(previous, path, answer) }))),
    [path, requestKey],
  );

  return {
    ...readServerData(path, state, requestKey),
    reload: () => setReloadCount(count => count + 1),
  };
}
