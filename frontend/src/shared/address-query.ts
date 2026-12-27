import { useEffect, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';

export type QueryValue = string | number | null;
export type AddressQuery = Record<string, QueryValue>;

function normalizePath(path: string): string {
  return path.length > 1 && path.endsWith('/') ? path.slice(0, -1) : path;
}

export function isSamePath(pathname: string, targetPath: string): boolean {
  return normalizePath(pathname) === normalizePath(targetPath);
}

/** Matches a path and, when provided, the history state tab for screens that share one address. */
export function matchesAddress(pathname: string, targetPath: string, state: unknown, tab?: string): boolean {
  return isSamePath(pathname, targetPath) && (tab === undefined || (state as { tab?: unknown } | null)?.tab === tab);
}

export function readAddressQuery<Query extends AddressQuery>(search: string, emptyQuery: Query): Query {
  const params = new URLSearchParams(search);
  const next: Record<string, QueryValue> = { ...emptyQuery };
  for (const key of Object.keys(emptyQuery)) {
    if (!params.has(key)) continue;
    const raw = params.get(key) ?? '';
    const fallback = emptyQuery[key];
    if (typeof fallback === 'number') {
      // Longer numbers are no page the server accepts.
      if (/^\d{1,9}$/.test(raw)) {
        const parsed = Number(raw);
        if (fallback < 1 || parsed >= 1) next[key] = parsed;
      }
    } else {
      next[key] = raw;
    }
  }
  return next as Query;
}

export function writeAddressQuery<Query extends AddressQuery>(path: string, query: Query, emptyQuery: Query): string {
  const params = new URLSearchParams();
  for (const key of Object.keys(emptyQuery)) {
    const value = query[key];
    const fallback = emptyQuery[key];
    if (value === fallback || value === null) continue;
    if (typeof value === 'string') {
      if (fallback === '' && value.trim() === '') continue;
      params.set(key, value);
    } else {
      params.set(key, String(value));
    }
  }
  const text = params.toString();
  return text ? `${path}?${text}` : path;
}

function queriesEqual<Query extends AddressQuery>(a: Query, b: Query, emptyQuery: Query): boolean {
  return Object.keys(emptyQuery).every(key => a[key] === b[key]);
}

export function useAddressQuery<Query extends AddressQuery>(
  path: string,
  emptyQuery: Query,
  activeTab?: { current: string; target: string },
): [Query, Dispatch<SetStateAction<Query>>] {
  const enabled = activeTab === undefined || activeTab.current === activeTab.target;
  const targetTab = activeTab?.target;
  const active = enabled && isSamePath(window.location.pathname, path);
  const search = active ? window.location.search : '';
  const [query, setQuery] = useState<Query>(() => (active ? readAddressQuery(search, emptyQuery) : emptyQuery));
  const [wasActive, setWasActive] = useState(active);

  if (active !== wasActive) {
    setWasActive(active);
    if (active && search !== '') {
      const next = readAddressQuery(search, emptyQuery);
      if (!queriesEqual(query, next, emptyQuery)) setQuery(next);
    }
  }

  useEffect(() => {
    if (!active) return;
    const nextAddress = writeAddressQuery(path, query, emptyQuery);
    if (`${window.location.pathname}${window.location.search}` !== nextAddress) {
      window.history.replaceState(window.history.state, '', nextAddress);
    }
  }, [active, path, query, emptyQuery]);

  useEffect(() => {
    const onPopState = () => {
      if (!matchesAddress(window.location.pathname, path, window.history.state, targetTab)) return;
      const next = readAddressQuery(window.location.search, emptyQuery);
      setQuery(current => (queriesEqual(current, next, emptyQuery) ? current : next));
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, [path, emptyQuery, targetTab]);

  return [query, setQuery];
}
