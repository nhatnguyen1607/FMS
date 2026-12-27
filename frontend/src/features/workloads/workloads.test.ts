import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import { describeMissing, nameNumber } from '../../shared/faculty-numbers';
import { countRules, describeSize, hasNothingToSave, parseNumber, readForm, readRules } from './rule-form';
import type { RuleForm } from './rule-form';
import { canExportWorkloads, canSeeRules, canSeeWorkloads, hasOwnWorkload } from './workloads-access';
import { emptyWorkloadsQuery, hasFilters, workloadsExportPath, workloadsPath } from './workloads-api';
import type { FacultyRule } from './workloads-api';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';
const rule = (code: string, value: number, approvedAt: string | null = '2026-12-25T00:00:00Z', min: number | null = null, max: number | null = null): FacultyRule =>
  ({ rule: { code, min, max, value }, approvedAt, approvedBy: null });
const form = (values: RuleForm['values'], sizes: RuleForm['sizes'] = [{ from: '0', value: '' }]): RuleForm => ({ values, sizes });

describe('rule form', () => {
  test('sends back what it read', () => {
    const rules = [rule('HOURS_PER_CREDIT', 15), rule('K_SIZE', 1, null, 0, 60), rule('K_SIZE', 1.2, null, 61)];
    expect(readRules(readForm(rules))).toEqual({
      problems: {}, rules: [{ code: 'HOURS_PER_CREDIT', value: 15 }, { code: 'K_SIZE', min: 0, value: 1 }, { code: 'K_SIZE', min: 61, value: 1.2 }],
    });
  });

  test('leaves out what is not decided', () => {
    expect(readRules(readForm([]))).toEqual({ rules: [], problems: {} });
    expect(readRules(form({ PASS_MARK: ' ' }))).toEqual({ rules: [], problems: {} });
  });

  test('an untouched empty form has nothing to save, an emptied one does', () => {
    expect(hasNothingToSave([], [])).toBe(true);
    expect(hasNothingToSave([rule('PASS_MARK', 5)], [])).toBe(false);
    expect(hasNothingToSave([], [{ code: 'PASS_MARK', value: 5 }])).toBe(false);
  });

  test.each([['1,25', 1.25], ['1.5', 1.5], ['270', 270], ['1,234', null], ['-1', null], ['1e3', null], ['', null]])('reads %j as %s', (text, value) => {
    expect(parseNumber(text)).toBe(value);
  });

  test.each<[RuleForm, string]>([
    [form({ PASS_MARK: '11' }), 'Mức điểm đạt phải là số từ 0 đến 10'],
    [form({ SUPERVISED_THESES: '2,5' }), 'số nguyên'],
    [form({ THESIS_WEIGHT_COUNCIL: '100' }), 'đủ ba trọng số'],
    [form({ THESIS_WEIGHT_COUNCIL: '40', THESIS_WEIGHT_REVIEWER: '30', THESIS_WEIGHT_SUPERVISOR: '20' }), 'tổng đúng 100%'],
    [form({}, [{ from: '0', value: '1' }, { from: '0', value: '2' }]), 'lớn hơn bậc trước'],
    [form({}, [{ from: '0', value: '1' }, { from: '61', value: '' }]), 'Hệ số sĩ số lớp phải là số'],
  ])('refuses a wrong number', (wrong, problem) => expect(firstOf(readRules(wrong).problems)).toContain(problem));

  test('names every wrong number and sends none', () => {
    const { rules, problems } = readRules(form({ PASS_MARK: '11', HOURS_PER_CREDIT: 'x', THESIS_HOURS: '5' }, [{ from: '0', value: '1' }, { from: '', value: '' }]));
    expect(rules).toEqual([]);
    expect(Object.keys(problems)).toEqual(['HOURS_PER_CREDIT', 'PASS_MARK', 'K_SIZE-1-value', 'K_SIZE-1-from']);
  });

  test('adds weights with decimals exactly', () => {
    expect(firstOf(readRules(form({ THESIS_WEIGHT_COUNCIL: '33,4', THESIS_WEIGHT_REVIEWER: '33,3', THESIS_WEIGHT_SUPERVISOR: '33,3' })).problems)).toBe('');
  });

  test('counts the size tiers as one number', () => {
    expect(countRules([rule('K_SIZE', 1, null, 0, 60), rule('K_SIZE', 1.2, null, 61), rule('PASS_MARK', 5)])).toEqual({ approved: 1, waiting: 1, missing: 16 });
    expect([describeSize({ min: 0, max: 60 }), describeSize({ min: 61, max: null })]).toEqual(['Từ 0 đến 60 sinh viên', 'Từ 61 sinh viên']);
  });

  test('validates INDEXED_PAPER_TARGET as a whole number between 1 and 10000', () => {
    expect(nameNumber('INDEXED_PAPER_TARGET')).toBe('Chỉ tiêu bài ISI và Scopus trong năm');
    expect(readRules(form({ INDEXED_PAPER_TARGET: '1' }))).toEqual({ problems: {}, rules: [{ code: 'INDEXED_PAPER_TARGET', value: 1 }] });
    expect(readRules(form({ INDEXED_PAPER_TARGET: '10000' }))).toEqual({ problems: {}, rules: [{ code: 'INDEXED_PAPER_TARGET', value: 10000 }] });
    expect(firstOf(readRules(form({ INDEXED_PAPER_TARGET: '0' })).problems)).toContain('từ 1 đến 10.000');
    expect(firstOf(readRules(form({ INDEXED_PAPER_TARGET: '10001' })).problems)).toContain('từ 1 đến 10.000');
    expect(firstOf(readRules(form({ INDEXED_PAPER_TARGET: '2,5' })).problems)).toContain('số nguyên');
  });
});

test('missing numbers have a name', () => {
  expect(describeMissing(['QUOTA', 'K_SIZE'])).toBe('Định mức do Phòng Tổ chức gửi; Hệ số sĩ số lớp');
});

test('only the dean and the department head look at other people', () => {
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'] as const).filter(canSeeWorkloads)).toEqual(['Dean', 'DepartmentHead']);
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'] as const).filter(canExportWorkloads)).toEqual(['Dean']);
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Lecturer', 'Secretary'] as const).filter(role => !canSeeRules(role))).toEqual(['Admin']);
  expect(hasOwnWorkload('Lecturer')).toBe(true);
  expect(hasOwnWorkload('Secretary')).toBe(false);
});

test('the list asks for the chosen year, or for the current one', () => {
  expect(workloadsPath(emptyWorkloadsQuery, '2026')).toBe('/workloads?academicYear=2026&page=1&pageSize=20');
  expect(workloadsPath({ ...emptyWorkloadsQuery, year: '2025', state: 'BELOW' }, '2026')).toBe('/workloads?academicYear=2025&state=BELOW&page=1&pageSize=20');
  expect(workloadsPath({ ...emptyWorkloadsQuery, year: '2025', overloaded: 'true' }, '2026')).toBe('/workloads?academicYear=2025&overloaded=true&page=1&pageSize=20');
  expect(hasFilters({ ...emptyWorkloadsQuery, overloaded: 'true' })).toBe(true);
  expect(hasFilters(emptyWorkloadsQuery)).toBe(false);
  expect(workloadsPath(emptyWorkloadsQuery, '')).toBeNull();
  expect(workloadsExportPath({ ...emptyWorkloadsQuery, year: '2025', state: 'BELOW', page: 3 }, '2026')).toBe('/workloads/export?academicYear=2025&state=BELOW');
  expect(workloadsExportPath(emptyWorkloadsQuery, '')).toBeNull();
});
