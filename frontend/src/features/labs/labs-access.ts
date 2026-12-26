import type { ActiveRole } from '../../shared/session';

export function canSeeLabs({ role, portfolio }: ActiveRole): boolean {
  return role !== 'ViceDean' || portfolio === 'facilities';
}

export function canManageRooms({ role }: ActiveRole): boolean {
  return role === 'Admin';
}

export function canBookLabs({ role }: ActiveRole): boolean {
  return role === 'Lecturer' || role === 'DepartmentHead' || role === 'Secretary';
}

export function canApproveBookings({ role, portfolio }: ActiveRole): boolean {
  return role === 'Secretary' || (role === 'ViceDean' && portfolio === 'facilities');
}

export function canReportEquipment(active: ActiveRole): boolean {
  return active.role !== 'Admin' && canSeeLabs(active);
}

export function canHandleReports({ role }: ActiveRole): boolean {
  return role === 'Secretary';
}

export function canFilterBookingsByDepartment(active: ActiveRole): boolean {
  return canSeeLabs(active) && active.role !== 'Lecturer' && active.role !== 'DepartmentHead';
}
