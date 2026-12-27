import type { Role } from '../../shared/roles';

/** Quotas of other people are for the Dean. A department head only sees who is short of teaching hours. */
export function canSeeWorkloads(role: Role): boolean {
  return role === 'Dean' || role === 'DepartmentHead';
}

export function canSeeRules(role: Role): boolean {
  return role !== 'Admin';
}

export function hasOwnWorkload(role: Role): boolean {
  return role !== 'Admin' && role !== 'Secretary';
}

export function canExportWorkloads(role: Role): boolean {
  return role === 'Dean';
}
