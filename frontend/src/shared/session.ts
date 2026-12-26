import type { Role } from './roles';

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
};

export type ActiveRole = Pick<Assignment, 'role' | 'portfolio'>;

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

export function formatAssignmentScope(assignment: Assignment): string {
  const baseScope = assignment.facultyName ?? 'Toàn trường';
  if (assignment.departmentName) return `${baseScope} · ${assignment.departmentName}`;
  if (assignment.portfolio) return `${baseScope} · ${portfolioLabels[assignment.portfolio]}`;
  return baseScope;
}
