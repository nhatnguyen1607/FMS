import { expect, test } from 'vitest';
import { listProblems } from './form-problems';

test('keeps the fields that are wrong in their order', () => {
  const problems = listProblems({ title: 'Hãy nhập tiêu đề.', room: '', day: false, time: 'Hãy nhập giờ.' });
  expect(Object.entries(problems)).toEqual([['title', 'Hãy nhập tiêu đề.'], ['time', 'Hãy nhập giờ.']]);
});
