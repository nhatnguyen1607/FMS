import { expect, test } from 'vitest';
import { findPdfProblem } from './pdf-file';

test('refuses a file that the server would refuse', () => {
  expect(findPdfProblem(null)).not.toBe('');
  expect(findPdfProblem({ name: 'a.docx', size: 10 })).toContain('PDF');
  expect(findPdfProblem({ name: 'a.pdf', size: 20 * 1024 * 1024 + 1 })).toContain('20 MB');
  expect(findPdfProblem({ name: 'A.PDF', size: 20 * 1024 * 1024 })).toBe('');
});
