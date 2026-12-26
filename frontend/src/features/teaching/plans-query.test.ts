import { expect, test } from 'vitest';
import { emptyPlansQuery, planExportPath, plansPath } from './plans-query';

test('shows the current semester until the person chooses one', () => {
  expect(plansPath(emptyPlansQuery, 's1')).toBe('/teaching-plans?semesterId=s1&page=1&pageSize=20');
  expect(plansPath({ ...emptyPlansQuery, semesterId: 's2', status: 'DRAFT' }, 's1')).toBe('/teaching-plans?semesterId=s2&status=DRAFT&page=1&pageSize=20');
  expect(plansPath({ ...emptyPlansQuery, semesterId: '' }, 's1')).toBe('/teaching-plans?page=1&pageSize=20');
  expect(plansPath({ ...emptyPlansQuery, semesterId: '', overdue: 'true' }, 's1')).toBe('/teaching-plans?overdue=true&page=1&pageSize=20');
});

test('builds the export path for a teaching plan', () => {
  expect(planExportPath('plan-1')).toBe('/teaching-plans/plan-1/export');
});
