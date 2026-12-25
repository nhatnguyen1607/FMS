import type { Page } from '../../shared/list-query';

export type HistorySource = 'person' | 'system' | '';

export type HistoryPerson = {
  id: string;
  name: string;
  email: string | null;
};

export type HistoryItem = {
  id: string;
  at: string;
  person: HistoryPerson | null;
  action: string;
  recordType: string;
  recordId: string;
  recordName: string | null;
  ipAddress: string | null;
  oldValue: unknown;
  newValue: unknown;
  valuesHidden: boolean;
  names: Record<string, string>;
};

export type HistoryPage = Page<HistoryItem>;
