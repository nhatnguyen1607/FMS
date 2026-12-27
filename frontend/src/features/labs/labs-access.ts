import type { ActiveRole } from '../../shared/session';

export function canSeeLabs({ role, portfolio }: ActiveRole): boolean {
  return role !== 'ViceDean' || portfolio === 'facilities';
}

/** Bookings and damage reports are the work of the faculties. Admin IT only keeps the rooms and the equipment. */
export function canSeeRoomUse(active: ActiveRole): boolean {
  return active.role !== 'Admin' && canSeeLabs(active);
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

export function canHandleReports({ role }: ActiveRole): boolean {
  return role === 'Secretary';
}

export function canFilterBookingsByDepartment(active: ActiveRole): boolean {
  return canSeeRoomUse(active) && active.role !== 'Lecturer' && active.role !== 'DepartmentHead';
}
