import { listPath } from '../../shared/list-query';
import type { PlanStatus } from './teaching-api';

/** A null semester means that the person has not chosen one yet, so the current semester is shown. */
export type PlansQuery = { semesterId: string | null; facultyId: string; departmentId: string; status: '' | PlanStatus; overdue: '' | 'true'; page: number };

export const emptyPlansQuery: PlansQuery = { semesterId: null, facultyId: '', departmentId: '', status: '', overdue: '', page: 1 };

export function plansPath({ page, semesterId, ...filters }: PlansQuery, currentSemesterId: string | undefined): string {
  return listPath('/teaching-plans', { semesterId: semesterId ?? currentSemesterId, ...filters }, page);
}

export function planExportPath(planId: string): string {
  return `/teaching-plans/${planId}/export`;
}
