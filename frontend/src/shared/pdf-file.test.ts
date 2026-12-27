import { expect, test } from 'vitest';
import { findPdfProblem, formatFileSize } from './pdf-file';

test('refuses a file that the server would refuse', () => {
  expect(findPdfProblem(null)).not.toBe('');
  expect(findPdfProblem({ name: 'a.docx', size: 10 })).toContain('PDF');
  expect(findPdfProblem({ name: 'a.pdf', size: 0 })).not.toBe('');
});

test('takes a PDF of any size', () => {
  expect(findPdfProblem({ name: 'A.PDF', size: 3 * 1024 ** 3 })).toBe('');
});

test('formats file sizes in Vietnamese units from bytes to gigabytes', () => {
  expect(formatFileSize(0)).toBe('0 B');
  expect(formatFileSize(512)).toBe('512 B');
  expect(formatFileSize(1536)).toBe('1,5 KB');
  expect(formatFileSize(2048)).toBe('2 KB');
  expect(formatFileSize(2.5 * 1024 * 1024)).toBe('2,5 MB');
  expect(formatFileSize(1.5 * 1024 ** 3)).toBe('1,5 GB');
});
