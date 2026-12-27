import { formatNumber } from './format-number';

/** What is wrong with a chosen file, or an empty text. The server looks at the content too; this only saves waiting for an upload that is refused. */
export function findPdfProblem(file: Pick<File, 'name' | 'size'> | null): string {
  if (!file) return 'Hãy chọn một tệp PDF.';
  if (!file.name.toLowerCase().endsWith('.pdf')) return 'Tệp phải là PDF.';
  return file.size === 0 ? 'Tệp không có nội dung. Hãy chọn tệp khác.' : '';
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${formatNumber(bytes)} B`;
  if (bytes < 1024 * 1024) return `${formatNumber(Math.round(bytes / 102.4) / 10)} KB`;
  if (bytes < 1024 ** 3) return `${formatNumber(Math.round(bytes / (1024 * 102.4)) / 10)} MB`;
  return `${formatNumber(Math.round(bytes / (1024 * 1024 * 102.4)) / 10)} GB`;
}
