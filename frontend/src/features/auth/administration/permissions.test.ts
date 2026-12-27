import { expect, test } from 'vitest';
import type { Role } from '../../../shared/roles';
import { canChangeStatus, canGrant, canManageAccounts, canRevoke } from './permissions';

const actor = (role: Role) => ({ id: 'me', activeAssignment: { role } });
const me = { id: 'me' };
const other = { id: 'other' };

test('only Admin IT locks accounts, and never the own one', () => {
  expect(canChangeStatus(actor('Admin'), other)).toBe(true);
  expect(canChangeStatus(actor('Admin'), me)).toBe(false);
  expect(canChangeStatus(actor('Dean'), other)).toBe(false);
});

test('a Dean neither grants nor revokes roles', () => {
  expect(canManageAccounts(actor('Admin'))).toBe(true);
  expect(canManageAccounts(actor('Dean'))).toBe(false);
  expect(canRevoke(actor('Dean'), other, 'Lecturer')).toBe(false);
  expect(canRevoke(actor('Dean'), other, 'DepartmentHead')).toBe(false);
});

test('Admin IT grants to everybody else', () => {
  expect(canGrant(actor('Admin'), other)).toBe(true);
  expect(canGrant(actor('Admin'), me)).toBe(false);
  expect(canGrant(actor('Dean'), other)).toBe(false);
});

test('Admin IT revokes every role except the own Admin role', () => {
  expect(canRevoke(actor('Admin'), other, 'Admin')).toBe(true);
  expect(canRevoke(actor('Admin'), me, 'Lecturer')).toBe(true);
  expect(canRevoke(actor('Admin'), me, 'Admin')).toBe(false);
});
