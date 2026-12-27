import { describe, expect, test } from 'vitest';
import { isSamePath, matchesAddress, readAddressQuery, writeAddressQuery } from './address-query';

const emptyThesisLike = {
  search: '',
  semesterId: null as string | null,
  late: '',
  status: 'STUDYING',
  page: 1,
};

describe('isSamePath', () => {
  test('matches exact paths and trailing slashes while rejecting subpaths', () => {
    expect(isSamePath('/theses', '/theses')).toBe(true);
    expect(isSamePath('/theses/', '/theses')).toBe(true);
    expect(isSamePath('/theses', '/theses/')).toBe(true);
    expect(isSamePath('/', '/')).toBe(true);
    expect(isSamePath('/theses/123', '/theses')).toBe(false);
    expect(isSamePath('/theses-other', '/theses')).toBe(false);
  });
});

describe('matchesAddress', () => {
  test('requires the history tab to match when a tab is specified', () => {
    expect(matchesAddress('/administration', '/administration', { tab: 'people' }, 'people')).toBe(true);
    expect(matchesAddress('/administration', '/administration', { tab: 'faculties' }, 'people')).toBe(false);
    expect(matchesAddress('/administration', '/administration', null, 'people')).toBe(false);
    expect(matchesAddress('/theses', '/administration', { tab: 'people' }, 'people')).toBe(false);
    expect(matchesAddress('/theses', '/theses', null)).toBe(true);
  });
});

describe('readAddressQuery', () => {
  test('returns defaults for an empty search and ignores unknown parameters', () => {
    expect(readAddressQuery('', emptyThesisLike)).toEqual(emptyThesisLike);
    expect(readAddressQuery('?unknown=foo&extra=1', emptyThesisLike)).toEqual(emptyThesisLike);
  });

  test('distinguishes missing semesterId (null) from empty (all semesters) and filled value', () => {
    expect(readAddressQuery('?late=true', emptyThesisLike).semesterId).toBeNull();
    expect(readAddressQuery('?semesterId=&late=true', emptyThesisLike)).toEqual({
      ...emptyThesisLike,
      semesterId: '',
      late: 'true',
    });
    expect(readAddressQuery('?semesterId=s1', emptyThesisLike).semesterId).toBe('s1');
  });

  test('respects non-empty string defaults and validates numeric fields', () => {
    const emptyHistory = { source: 'person', search: '', page: 1 };
    expect(readAddressQuery('?source=system&search=abc&page=3', emptyHistory)).toEqual({
      source: 'system',
      search: 'abc',
      page: 3,
    });
    expect(readAddressQuery('?page=0', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?page=-1', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?page=abc', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?page=1.5', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?page=', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?page=99999999999999999999', emptyThesisLike).page).toBe(1);
    expect(readAddressQuery('?status=ALL', emptyThesisLike).status).toBe('ALL');
  });
});

describe('writeAddressQuery', () => {
  test('omits defaults, null values and whitespace-only values when default is empty string', () => {
    expect(writeAddressQuery('/theses', emptyThesisLike, emptyThesisLike)).toBe('/theses');
    expect(writeAddressQuery('/theses', { ...emptyThesisLike, search: '   ' }, emptyThesisLike)).toBe('/theses');
  });

  test('writes empty semesterId when default is null and round-trips filters', () => {
    const thesisAllTerms = { ...emptyThesisLike, semesterId: '', late: 'true' };
    const writtenThesis = writeAddressQuery('/theses', thesisAllTerms, emptyThesisLike);
    expect(writtenThesis).toBe('/theses?semesterId=&late=true');
    expect(readAddressQuery(writtenThesis.slice('/theses'.length), emptyThesisLike)).toEqual(thesisAllTerms);

    const emptyWorkloads = { year: null as string | null, overloaded: '', page: 1 };
    const workloadsQuery = { year: '2025', overloaded: 'true', page: 2 };
    const writtenWorkloads = writeAddressQuery('/workloads', workloadsQuery, emptyWorkloads);
    expect(writtenWorkloads).toBe('/workloads?year=2025&overloaded=true&page=2');
    expect(readAddressQuery(writtenWorkloads.slice('/workloads'.length), emptyWorkloads)).toEqual(workloadsQuery);
  });

  test('omits non-empty string defaults when unchanged and writes them when changed', () => {
    const emptyHistory = { source: 'person', page: 1 };
    expect(writeAddressQuery('/history', emptyHistory, emptyHistory)).toBe('/history');
    expect(writeAddressQuery('/history', { source: 'system', page: 1 }, emptyHistory)).toBe('/history?source=system');
  });
});
