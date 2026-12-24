import type { Assignment } from '../auth-api';

export const api = '/api/v1';

export type Faculty = { id: string; name: string; departmentCount: number; userCount: number };
export type Department = { id: string; facultyId: string; facultyName: string; name: string; userCount: number };

export const statusLabels = {
  ACTIVE: 'Đang hoạt động',
  BLOCKED: 'Đã khóa',
} as const;

export type AccountStatus = keyof typeof statusLabels;

export type Account = {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  status: AccountStatus;
  departmentId: string | null;
  assignedElsewhere: boolean;
  assignments: Assignment[];
};

export type AccountPage = { items: Account[]; total: number; page: number; pageSize: number };

export function hasNoRights(account: Account): boolean {
  return account.assignments.length === 0 && !account.assignedElsewhere;
}
