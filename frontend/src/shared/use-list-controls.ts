import { useEffect, useState } from 'react';
import { countPages } from './list-query';
import type { Page } from './list-query';
import type { ServerData } from './server-data';

const typingDelay = 300;

/** Applies typed search text after a pause and restores the previous value when the caller refuses the change. */
export function scheduleSearch(
  text: string,
  applied: string,
  onApply: (text: string) => boolean | void,
  onReject: (applied: string) => void,
  delay = typingDelay,
): (() => void) | undefined {
  if (text === applied) return undefined;
  const timer = setTimeout(() => {
    if (onApply(text) === false) onReject(applied);
  }, delay);
  return () => clearTimeout(timer);
}

/** Text that is applied to the list shortly after the last key. `onApply` must keep its identity between renders. */
export function useSearchText(applied: string, onApply: (text: string) => boolean | void) {
  const [text, setText] = useState(applied);
  const [lastApplied, setLastApplied] = useState(applied);

  if (applied !== lastApplied) {
    setLastApplied(applied);
    setText(applied);
  }

  useEffect(() => scheduleSearch(text, applied, onApply, setText), [text, applied, onApply]);

  return [text, setText] as const;
}

/** Goes back to the last page when the list became shorter. `onPageChange` must keep its identity between renders. */
export function useLastPage(list: ServerData<Page<unknown>>, page: number, onPageChange: (page: number) => void) {
  const lastPage = list.data ? countPages(list.data.total) : page;
  const isPastLastPage = !list.loading && page > lastPage;

  useEffect(() => {
    if (isPastLastPage) onPageChange(lastPage);
  }, [isPastLastPage, lastPage, onPageChange]);
}
