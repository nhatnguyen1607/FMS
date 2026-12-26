import { listPath } from '../../shared/list-query';
import type { HistorySource } from './history-api';
import type { everyTypeLabels, RecordType } from './history-words';

export type TypeFilter = keyof typeof everyTypeLabels | RecordType;

export type HistoryQuery = {
  search: string;
  recordType: TypeFilter;
  source: HistorySource;
  from: string;
  to: string;
  page: number;
};

export const emptyHistoryQuery: HistoryQuery = {
  search: '',
  recordType: '',
  source: 'person',
  from: '',
  to: '',
  page: 1,
};

export function isInvalidDateRange({ from, to }: Pick<HistoryQuery, 'from' | 'to'>): boolean {
  return from !== '' && to !== '' && from > to;
}

export function hasActiveHistoryFilters({ search, recordType, source, from, to }: HistoryQuery): boolean {
  return search.trim() !== '' || recordType !== '' || source !== 'person' || from !== '' || to !== '';
}

export function historyPath(query: HistoryQuery): string | null {
  if (isInvalidDateRange(query)) return null;
  const { page, ...filters } = query;
  return listPath('/audit-logs', filters, page);
}
