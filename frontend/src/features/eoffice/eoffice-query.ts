import { listPath } from '../../shared/list-query';
import type { RequestKind, RequestStatus } from './eoffice-api';

export type RequestGroup = {
  status: '' | RequestStatus;
  waiting: '' | 'true';
  overdue: '' | 'true';
};

export type RequestsQuery = RequestGroup & {
  search: string;
  kind: '' | RequestKind;
  facultyId: string;
  departmentId: string;
  page: number;
};

export const everyRequestGroup: RequestGroup = { status: '', waiting: '', overdue: '' };

export const emptyRequestsQuery: RequestsQuery = {
  search: '',
  kind: '',
  facultyId: '',
  departmentId: '',
  ...everyRequestGroup,
  page: 1,
};

export function requestsPath({ page, ...filters }: RequestsQuery, onlyOwn: boolean): string {
  return listPath('/requests', { ...filters, mine: onlyOwn ? 'true' : undefined }, page);
}

export function toggleRequestGroup(query: RequestsQuery, group: Partial<RequestGroup>): RequestGroup {
  const next = { ...everyRequestGroup, ...group };
  return query.status === next.status && query.waiting === next.waiting && query.overdue === next.overdue
    ? everyRequestGroup
    : next;
}
