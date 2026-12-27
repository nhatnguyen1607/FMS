import { describe, expect, test } from 'vitest';
import { findTypedDayProblem, readTypedDay, shapeTypedDay } from './date-input';

describe('shapeTypedDay', () => {
  test.each([
    ['0', '0'], ['02', '02'], ['0201', '02/01'], ['02/012', '02/01/2'], ['02012027', '02/01/2027'], ['2.1.2027', '2/1/2027'],
    ['2-1-2027', '2/1/2027'], ['02/', '02/'], ['02/01/20279', '02/01/2027'], ['ab', ''],
  ])('%s becomes %s', (typed, shaped) => expect(shapeTypedDay(typed)).toBe(shaped));
});

describe('readTypedDay', () => {
  test.each([
    ['02/01/2027', '2027-01-02'], ['2/1/2027', '2027-01-02'], ['29/02/2028', '2028-02-29'],
    ['29/02/2027', ''], ['31/04/2027', ''], ['01/13/2027', ''], ['02/01/27', ''], ['02/01', ''], ['', ''],
  ])('%s is %s', (typed, day) => expect(readTypedDay(typed)).toBe(day));
});

describe('findTypedDayProblem', () => {
  test.each([
    ['', ''],
    ['02/01/2027', ''],
    ['29/02/2028', ''],
  ])('%s has no problem', (typed, expected) => expect(findTypedDayProblem(typed)).toBe(expected));

  test.each([
    '31/02/2027',
    '29/02/2027',
    '31/04/2027',
    '01/13/2027',
    '00/01/2027',
  ])('%s reports a non-existent calendar day', typed => {
    expect(findTypedDayProblem(typed)).toBe('Ngày này không có trong lịch.');
  });

  test.each([
    '02',
    '02/01',
    '02/01/27',
    '31/02/202',
  ])('%s asks for a complete day', typed => {
    expect(findTypedDayProblem(typed)).toBe('Hãy nhập đủ ngày/tháng/năm, ví dụ 02/01/2027.');
  });
});
