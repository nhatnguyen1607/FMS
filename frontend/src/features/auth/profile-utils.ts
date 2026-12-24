import type { Role } from '../../shared/roles';
import type { BadgeTone } from '../../shared/StatusBadge';
import type { Assignment, UserProfile } from './auth-api';

export function roleBadgeTone(role: Role): BadgeTone {
  if (role === 'Admin' || role === 'Dean' || role === 'ViceDean') return 'info';
  return 'neutral';
}

export function resolveProfileWorkplace(
  profile: Pick<UserProfile, 'facultyName' | 'departmentName'>,
  activeAssignment: Assignment,
): { faculty: string | null; department: string | null } {
  if (profile.facultyName || profile.departmentName) {
    return { faculty: profile.facultyName, department: profile.departmentName };
  }

  return {
    faculty: activeAssignment.role === 'Admin' ? 'Toàn trường' : activeAssignment.facultyName,
    department: activeAssignment.departmentName,
  };
}

export function formatProfileDate(iso: string): string | null {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return null;
  const day = String(date.getDate()).padStart(2, '0');
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const year = date.getFullYear();
  return `${day}/${month}/${year}`;
}
