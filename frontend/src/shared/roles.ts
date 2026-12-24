export const roleLabels = {
  Dean: 'Trưởng khoa',
  ViceDean: 'Phó Trưởng khoa',
  DepartmentHead: 'Trưởng Bộ môn',
  Lecturer: 'Giảng viên',
  Secretary: 'Giáo vụ / Thư ký',
  Admin: 'Quản trị viên',
} as const;

export type Role = keyof typeof roleLabels;
