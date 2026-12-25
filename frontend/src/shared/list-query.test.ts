import { describe, expect, test } from 'vitest';
import { changeFilters, countPages, dropDeletedPlaces, exportPath, hasActiveFilters, listPath, pageRange } from './list-query';

const emptyQuery = { search: '', facultyId: '', departmentId: '', role: '', page: 1 };

describe('listPath', () => {
  test('leaves out filters without a value and starts at page 1', () => {
    expect(listPath('/things', { search: '  ', role: '', status: undefined })).toBe('/things?page=1&pageSize=20');
    expect(listPath('/things', { search: ' a&b ' }, 2, 5)).toBe('/things?search=a%26b&page=2&pageSize=5');
  });
});

describe('exportPath', () => {
  test('leaves out empty filters and omits paging', () => {
    expect(exportPath('/things/export', { search: '  ', role: '', status: undefined })).toBe('/things/export');
    expect(exportPath('/things/export', { search: ' a&b ', status: 'OPEN' })).toBe('/things/export?search=a%26b&status=OPEN');
  });
});

describe('filters', () => {
  test('a deleted faculty or department no longer filters the list', () => {
    const query = { ...emptyQuery, search: 'anh', facultyId: 'f-1', departmentId: 'd-1', page: 2 };
    expect(dropDeletedPlaces(query, [{ id: 'f-1' }], [{ id: 'd-1' }])).toBe(query);
    expect(dropDeletedPlaces(query, [{ id: 'f-1' }], [])).toEqual({ ...query, departmentId: '', page: 1 });
    expect(dropDeletedPlaces(query, [], [{ id: 'd-1' }])).toEqual({ ...query, facultyId: '', departmentId: '', page: 1 });
  });

  test('a filter change returns to page 1 and keeps the other filters', () => {
    const query = { ...emptyQuery, search: 'anh', page: 4 };
    expect(changeFilters(query, { role: 'Lecturer' })).toEqual({ ...query, role: 'Lecturer', page: 1 });
  });

  test('blank text and the page number are not active filters', () => {
    const secondPage = { ...emptyQuery, page: 2 };
    expect(hasActiveFilters(secondPage)).toBe(false);
    expect(hasActiveFilters({ ...emptyQuery, search: '   ' })).toBe(false);
  });

  test.each([{ search: 'anh' }, { facultyId: 'f-1' }, { departmentId: 'd-1' }, { role: 'unassigned' }])(
    '%o is an active filter',
    changes => expect(hasActiveFilters({ ...emptyQuery, ...changes })).toBe(true),
  );
});

describe('pages', () => {
  test.each([[0, 1], [1, 1], [20, 1], [21, 2], [40, 2], [41, 3]])('%i people fill %i pages', (total, pages) => {
    expect(countPages(total)).toBe(pages);
  });

  test('the range follows the rows that are really shown', () => {
    expect(pageRange(1, 20)).toEqual({ first: 1, last: 20 });
    expect(pageRange(3, 7)).toEqual({ first: 41, last: 47 });
  });
});
