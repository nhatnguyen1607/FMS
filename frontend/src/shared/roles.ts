export const roleLabels = {
  Dean: 'Trưởng khoa',
  ViceDean: 'Phó Trưởng khoa',
  DepartmentHead: 'Trưởng Bộ môn',
  Lecturer: 'Giảng viên',
  Secretary: 'Giáo vụ Khoa',
  Admin: 'Admin IT',
} as const;

export type Role = keyof typeof roleLabels;

export const superAdminLabel = 'Super Admin';
export const roleOrder = Object.keys(roleLabels) as Role[];

export function compareRoles(a: Role, b: Role) {
  return roleOrder.indexOf(a) - roleOrder.indexOf(b);
}
