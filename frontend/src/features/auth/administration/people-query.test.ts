import { describe, expect, test } from 'vitest';
import { changeFilters, countPages, dropDeletedPlaces, emptyPeopleQuery, hasActiveFilters, pageRange, peoplePath } from './people-query';

describe('peoplePath', () => {
  test('sends only the page when no filter is set', () => {
    expect(peoplePath(emptyPeopleQuery)).toBe('/users?page=1&pageSize=20');
  });

  test('sends every filter that is set', () => {
    expect(peoplePath({ search: 'cb1', facultyId: 'f-1', departmentId: 'd-1', role: 'unassigned', status: 'BLOCKED', page: 3 }))
      .toBe('/users?search=cb1&facultyId=f-1&departmentId=d-1&role=unassigned&status=BLOCKED&page=3&pageSize=20');
  });

  test('trims the search text and escapes special characters', () => {
    const path = peoplePath({ ...emptyPeopleQuery, search: '  Hà & 50%_\\ ' });
    expect(new URLSearchParams(path.split('?')[1]).get('search')).toBe('Hà & 50%_\\');
    expect(peoplePath({ ...emptyPeopleQuery, search: '   ' })).toBe(peoplePath(emptyPeopleQuery));
  });

  test('takes another page size for a request that only needs the total', () => {
    expect(peoplePath({ role: 'unassigned' }, 1)).toBe('/users?role=unassigned&page=1&pageSize=1');
  });
});

describe('filters', () => {
  test('a deleted faculty or department no longer filters the list', () => {
    const query = { ...emptyPeopleQuery, search: 'anh', facultyId: 'f-1', departmentId: 'd-1', page: 2 };
    expect(dropDeletedPlaces(query, [{ id: 'f-1' }], [{ id: 'd-1' }])).toBe(query);
    expect(dropDeletedPlaces(query, [{ id: 'f-1' }], [])).toEqual({ ...query, departmentId: '', page: 1 });
    expect(dropDeletedPlaces(query, [], [{ id: 'd-1' }])).toEqual({ ...query, facultyId: '', departmentId: '', page: 1 });
  });

  test('a filter change returns to page 1 and keeps the other filters', () => {
    const query = { ...emptyPeopleQuery, search: 'anh', page: 4 };
    expect(changeFilters(query, { role: 'Lecturer' })).toEqual({ ...query, role: 'Lecturer', page: 1 });
  });

  test('blank text and the page number are not active filters', () => {
    const secondPage = { ...emptyPeopleQuery, page: 2 };
    expect(hasActiveFilters(secondPage)).toBe(false);
    expect(hasActiveFilters({ ...emptyPeopleQuery, search: '   ' })).toBe(false);
  });

  test.each([{ search: 'anh' }, { facultyId: 'f-1' }, { departmentId: 'd-1' }, { role: 'unassigned' as const }, { status: 'BLOCKED' as const }])(
    '%o is an active filter',
    changes => expect(hasActiveFilters({ ...emptyPeopleQuery, ...changes })).toBe(true),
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
