import { findPdfProblem } from '../../shared/pdf-file';
import type { AuthorRole, Category, OutputDetail } from './research-api';

/** The fields as they are typed. */
export type Declaration = {
  academicYear: string; category: '' | Category; title: string; doiOrCode: string; issnIsbn: string; role: '' | AuthorRole; totalAuthors: string;
};

export function emptyDeclaration(academicYear: string): Declaration {
  return { academicYear, category: '', title: '', doiOrCode: '', issnIsbn: '', role: '', totalAuthors: '' };
}

export function declarationOf({ output: { content, ownRole } }: OutputDetail): Declaration {
  return {
    academicYear: String(content.academicYear), category: content.category, title: content.title, doiOrCode: content.doiOrCode ?? '',
    issnIsbn: content.issnIsbn ?? '', role: ownRole ?? '', totalAuthors: String(content.totalAuthors),
  };
}

const mostAuthors = 5000;

/** What is wrong with the declaration, or an empty text. An output that is corrected keeps its evidence when no file is chosen. */
export function findDeclarationProblem(declaration: Declaration, file: File | null, hasEvidence: boolean): string {
  const authors = /^\d{1,4}$/.test(declaration.totalAuthors.trim()) ? Number(declaration.totalAuthors) : 0;
  if (!declaration.academicYear) return 'Hãy chọn năm học.';
  if (!declaration.category) return 'Hãy chọn loại công trình.';
  if (!declaration.title.trim()) return 'Hãy nhập tên công trình.';
  if (!declaration.role) return 'Hãy chọn vai trò tác giả của bạn.';
  if (authors < 1 || authors > mostAuthors) return `Tổng số tác giả là số nguyên từ 1 đến ${mostAuthors}.`;
  if (authors === 1 && declaration.role === 'CO_AUTHOR') return 'Công trình một tác giả thì bạn là tác giả chính.';
  return file || !hasEvidence ? findPdfProblem(file) : '';
}

export function declarationBody(declaration: Declaration, file: File | null, version?: string): FormData {
  const form = new FormData();
  for (const [name, value] of Object.entries(declaration)) form.append(name, value.trim());
  if (version) form.append('version', version);
  if (file) form.append('file', file);
  return form;
}
