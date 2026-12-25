export const historyAddress = '/history';

export type HistoryView = { area: 'history' };

/** Null when the address is not about history. */
export function readHistoryAddress(pathname: string): HistoryView | null {
  return pathname === historyAddress || pathname === `${historyAddress}/` ? { area: 'history' } : null;
}
