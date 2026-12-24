import { expect, test } from 'vitest';
import type { Role } from '../../../shared/roles';
import { canChangeStatus, canGrant, canRevoke, grantableRoles } from './permissions';

const actor = (role: Role) => ({ id: 'me', activeAssignment: { role } });
const me = { id: 'me' };
const other = { id: 'other' };

test('only Admin IT locks accounts, and never the own one', () => {
  expect(canChangeStatus(actor('Admin'), other)).toBe(true);
  expect(canChangeStatus(actor('Admin'), me)).toBe(false);
  expect(canChangeStatus(actor('Dean'), other)).toBe(false);
});

test('a Dean grants the roles inside a faculty, to other people only', () => {
  expect(grantableRoles(actor('Dean'))).toEqual(['ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary']);
  expect(canGrant(actor('Dean'), other)).toBe(true);
  expect(canGrant(actor('Dean'), me)).toBe(false);
});

test('Admin IT grants every role to everyone', () => {
  expect(grantableRoles(actor('Admin'))).toEqual(['Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary', 'Admin']);
  expect(canGrant(actor('Admin'), me)).toBe(true);
});

test('a role is revoked only by someone who may grant it', () => {
  expect(canRevoke(actor('Dean'), other, 'Lecturer')).toBe(true);
  expect(canRevoke(actor('Dean'), other, 'Dean')).toBe(false);
  expect(canRevoke(actor('Dean'), other, 'Admin')).toBe(false);
  expect(canRevoke(actor('Admin'), other, 'Admin')).toBe(true);
});

test('Admin IT cannot revoke the own Admin role', () => {
  expect(canRevoke(actor('Admin'), me, 'Admin')).toBe(false);
  expect(canRevoke(actor('Admin'), me, 'Lecturer')).toBe(true);
});
