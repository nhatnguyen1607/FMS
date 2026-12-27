import { expect, test } from 'vitest';
import { completeTime, isTime, shapeTypedTime } from './time-input';

test.each([['0', '0'], ['08', '08'], ['083', '08:3'], ['0830', '08:30'], ['8:30', '8:30'], ['8h30', '8:30'], ['14.15', '14:15'], ['08:305', '08:30'], ['ab', '']])(
  '%s becomes %s', (typed, shaped) => expect(shapeTypedTime(typed)).toBe(shaped));

test.each([['8:30', '08:30'], ['8', '08:00'], ['14', '14:00'], ['08:30', '08:30'], ['08:3', '08:3'], ['25', '25'], ['', '']])(
  '%s is completed to %s', (typed, time) => expect(completeTime(typed)).toBe(time));

test('knows a time of a day', () => {
  expect(['00:00', '08:30', '23:59'].every(isTime)).toBe(true);
  expect(['24:00', '08:60', '8:30', '08:3', ''].some(isTime)).toBe(false);
});
