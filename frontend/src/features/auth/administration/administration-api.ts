import type { Page } from '../../../shared/list-query';
import type { Assignment } from '../../../shared/session';

export type Faculty = { id: string; name: string; departmentCount: number; userCount: number };
export type Department = { id: string; facultyId: string; facultyName: string; name: string; userCount: number };

export const statusLabels = {
  ACTIVE: 'Đang hoạt động',
  BLOCKED: 'Đã khóa',
} as const;

/** People who still have rights although the personnel office no longer names them. */
export const missingLabel = 'Đã rời danh sách';

export type AccountStatus = keyof typeof statusLabels;

export type Account = {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  status: AccountStatus;
  departmentId: string | null;
  assignedElsewhere: boolean;
  noLongerReceived: boolean;
  assignments: Assignment[];
};

export type AccountPage = Page<Account>;

export function hasNoRights(account: Account): boolean {
  return account.assignments.length === 0 && !account.assignedElsewhere;
}
