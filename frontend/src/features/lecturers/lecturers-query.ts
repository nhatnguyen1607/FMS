import { exportPath, listPath } from '../../shared/list-query';
import type { AcademicRank, Degree } from './lecturers-api';

export type LecturerFilterValues = {
  search: string;
  facultyId: string;
  departmentId: string;
  academicRank: '' | AcademicRank | 'none';
  degree: '' | Degree | 'none';
};
export type LecturersQuery = LecturerFilterValues & { page: number };

export const emptyLecturersQuery: LecturersQuery = {
  search: '',
  facultyId: '',
  departmentId: '',
  academicRank: '',
  degree: '',
  page: 1,
};

export function lecturersPath({ page, ...filters }: LecturersQuery): string {
  return listPath('/lecturers', filters, page);
}

export function lecturersExportPath({ page, ...filters }: LecturersQuery): string {
  return exportPath('/lecturers/export', filters);
}
