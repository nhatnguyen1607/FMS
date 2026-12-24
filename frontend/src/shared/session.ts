import type { Role } from './roles';

export type Portfolio = 'training' | 'research';

export const portfolioLabels: Record<Portfolio, string> = {
  training: 'Đào tạo',
  research: 'Nghiên cứu',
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

export type Session = {
  id: string;
  name: string;
  email: string | null;
  assignments: Assignment[];
  activeAssignment: Assignment;
};

export function formatAssignmentScope(assignment: Assignment): string {
  const baseScope = assignment.facultyName ?? 'Toàn trường';
  if (assignment.departmentName) return `${baseScope} · ${assignment.departmentName}`;
  if (assignment.portfolio) return `${baseScope} · ${portfolioLabels[assignment.portfolio]}`;
  return baseScope;
}
