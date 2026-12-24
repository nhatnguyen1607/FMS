import { describe, expect, test } from 'vitest';
import { emptyPeopleQuery, peoplePath } from './people-query';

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
