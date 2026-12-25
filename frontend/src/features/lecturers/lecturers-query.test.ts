import { expect, test } from 'vitest';
import { emptyLecturersQuery, lecturersExportPath, lecturersPath } from './lecturers-query';

test('sends only the page when no filter is set', () => {
  expect(lecturersPath(emptyLecturersQuery)).toBe('/lecturers?page=1&pageSize=20');
});

test('sends every filter that is set', () => {
  expect(lecturersPath({ search: ' an ', facultyId: 'f-1', departmentId: 'd-1', academicRank: 'none', degree: 'TS', page: 2 }))
    .toBe('/lecturers?search=an&facultyId=f-1&departmentId=d-1&academicRank=none&degree=TS&page=2&pageSize=20');
});

test('builds export path with active filters and no paging', () => {
  expect(lecturersExportPath(emptyLecturersQuery)).toBe('/lecturers/export');
  expect(lecturersExportPath({ search: ' an ', facultyId: 'f-1', departmentId: 'd-1', academicRank: 'none', degree: 'TS', page: 3 }))
    .toBe('/lecturers/export?search=an&facultyId=f-1&departmentId=d-1&academicRank=none&degree=TS');
});
