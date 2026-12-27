import { expect, test } from 'vitest';
import { findPdfProblem } from './pdf-file';

test('refuses a file that the server would refuse', () => {
  expect(findPdfProblem(null)).not.toBe('');
  expect(findPdfProblem({ name: 'a.docx', size: 10 })).toContain('PDF');
  expect(findPdfProblem({ name: 'a.pdf', size: 0 })).not.toBe('');
});

test('takes a PDF of any size', () => {
  expect(findPdfProblem({ name: 'A.PDF', size: 3 * 1024 ** 3 })).toBe('');
});
