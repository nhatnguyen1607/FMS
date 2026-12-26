import { useEffect, useState } from 'react';
import { countPages } from './list-query';
import type { Page } from './list-query';
import type { ServerData } from './server-data';

const typingDelay = 300;

/** Text that is applied to the list shortly after the last key. `onApply` must keep its identity between renders. */
export function useSearchText(applied: string, onApply: (text: string) => void) {
  const [text, setText] = useState(applied);
  const [lastApplied, setLastApplied] = useState(applied);

  if (applied !== lastApplied) {
    setLastApplied(applied);
    setText(applied);
  }

  useEffect(() => {
    if (text === applied) return;
    const timer = setTimeout(() => onApply(text), typingDelay);
    return () => clearTimeout(timer);
  }, [text, applied, onApply]);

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
