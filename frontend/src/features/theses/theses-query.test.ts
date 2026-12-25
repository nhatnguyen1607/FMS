import { expect, test } from 'vitest';
import { councilsPath, emptyCouncilsQuery, emptyThesesQuery, everyGroup, hasFilters, thesesPath, toggleGroup } from './theses-query';

test('shows the current semester until the person chooses one', () => {
  expect(thesesPath(emptyThesesQuery, 's1')).toBe('/theses?semesterId=s1&page=1&pageSize=20');
  expect(thesesPath({ ...emptyThesesQuery, semesterId: '', step: '3' }, 's1')).toBe('/theses?step=3&page=1&pageSize=20');
  expect(councilsPath({ ...emptyCouncilsQuery, status: 'DRAFT' }, 's1')).toBe('/thesis-councils?semesterId=s1&status=DRAFT&page=1&pageSize=20');
});

test('a group replaces the other one and goes away when it is chosen again', () => {
  const late = { ...emptyThesesQuery, late: 'true' } as const;
  expect(toggleGroup(late, { step: '2' })).toEqual({ step: '2', status: '', late: '' });
  expect(toggleGroup(late, { late: 'true' })).toEqual(everyGroup);
});

test('knows when a filter is set', () => {
  expect(hasFilters({ ...emptyThesesQuery, page: 3 })).toBe(false);
  expect(hasFilters({ ...emptyThesesQuery, semesterId: '' })).toBe(true);
  expect(hasFilters({ ...emptyCouncilsQuery, status: 'DRAFT' })).toBe(true);
});
