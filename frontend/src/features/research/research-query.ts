import { exportPath, listPath } from '../../shared/list-query';
import type { Category, OutputStatus } from './research-api';

export type OutputsQuery = {
  search: string; academicYear: string; facultyId: string; departmentId: string; category: '' | Category; status: '' | OutputStatus; page: number;
};

export const emptyOutputsQuery: OutputsQuery = { search: '', academicYear: '', facultyId: '', departmentId: '', category: '', status: '', page: 1 };

export function outputsPath({ page, ...filters }: OutputsQuery, onlyOwn: boolean): string {
  return listPath('/research-outputs', { ...filters, mine: onlyOwn ? 'true' : undefined }, page);
}

/** Always exports the faculty list, never `mine`. */
export function outputsExportPath({ page, ...filters }: OutputsQuery): string {
  return exportPath('/research-outputs/export', filters);
}
