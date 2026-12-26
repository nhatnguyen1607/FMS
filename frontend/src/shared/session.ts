import type { Role } from './roles';
import { formatDay } from './semesters';

export type Portfolio = 'training' | 'research' | 'facilities';

export const portfolioLabels: Record<Portfolio, string> = {
  training: 'Đào tạo',
  research: 'Nghiên cứu',
  facilities: 'Cơ sở vật chất',
};

export type Assignment = {
  id: string;
  role: Role;
  facultyId: string | null;
  facultyName: string | null;
  departmentId: string | null;
  departmentName: string | null;
  portfolio: Portfolio | null;
  /** The last day of a role that belongs to another person and was passed on for some days. */
  actingUntil?: string | null;
};

export type ActiveRole = Pick<Assignment, 'role' | 'portfolio' | 'actingUntil'>;

export type Session = {
  id: string;
  name: string;
  email: string | null;
  assignments: Assignment[];
  activeAssignment: Assignment;
};

/** Teaching and theses belong to the training portfolio, so the other Vice Deans have none of these screens. */
export function isViceDeanOutsideTraining({ role, portfolio }: ActiveRole): boolean {
  return role === 'ViceDean' && portfolio !== 'training';
}

/** What cannot be undone or passes the right on stays with the Dean, whoever acts in that role. */
export function isDeanInPerson({ role, actingUntil }: Pick<Assignment, 'role' | 'actingUntil'>): boolean {
  return role === 'Dean' && !actingUntil;
}

export function formatAssignmentScope(assignment: Assignment): string {
  const baseScope = assignment.facultyName ?? 'Toàn trường';
  if (assignment.actingUntil) return `${baseScope} · theo ủy quyền đến ${formatDay(assignment.actingUntil)}`;
  if (assignment.departmentName) return `${baseScope} · ${assignment.departmentName}`;
  if (assignment.portfolio) return `${baseScope} · ${portfolioLabels[assignment.portfolio]}`;
  return baseScope;
}
