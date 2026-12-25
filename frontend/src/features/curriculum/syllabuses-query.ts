import { listPath } from '../../shared/list-query';
import type { SyllabusStatus } from './curriculum-api';

export type SyllabusesQuery = { search: string; facultyId: string; departmentId: string; status: '' | SyllabusStatus; page: number };

export const emptySyllabusesQuery: SyllabusesQuery = { search: '', facultyId: '', departmentId: '', status: '', page: 1 };

export function syllabusesPath({ page, ...filters }: SyllabusesQuery): string {
  return listPath('/syllabuses', filters, page);
}
