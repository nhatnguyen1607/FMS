const largestFile = 20 * 1024 * 1024;

/** What is wrong with a chosen file, or an empty text. The server looks at the content too; this only saves waiting for an upload that is refused. */
export function findPdfProblem(file: Pick<File, 'name' | 'size'> | null): string {
  if (!file) return 'Hãy chọn một tệp PDF.';
  if (!file.name.toLowerCase().endsWith('.pdf')) return 'Tệp phải là PDF.';
  return file.size > largestFile ? 'Tệp lớn hơn 20 MB. Hãy giảm dung lượng rồi chọn lại.' : '';
}
