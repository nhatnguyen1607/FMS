import { describe, expect, test } from 'vitest';
import { readTypedDay, shapeTypedDay } from './date-input';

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
