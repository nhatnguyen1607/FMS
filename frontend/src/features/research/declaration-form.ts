import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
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

export type DeclarationProblems = Problems<'academicYear' | 'category' | 'title' | 'role' | 'totalAuthors' | 'file'>;

/** An output that is corrected keeps its evidence when no file is chosen. */
export function checkDeclaration(declaration: Declaration, file: File | null, hasEvidence: boolean): DeclarationProblems {
  const authors = /^\d{1,4}$/.test(declaration.totalAuthors.trim()) ? Number(declaration.totalAuthors) : 0;
  return listProblems({
    academicYear: !declaration.academicYear && 'Hãy chọn năm học.',
    category: !declaration.category && 'Hãy chọn loại công trình.',
    title: !declaration.title.trim() && 'Hãy nhập tên công trình.',
    role: !declaration.role && 'Hãy chọn vai trò tác giả của bạn.',
    totalAuthors: authors < 1 || authors > mostAuthors ? `Tổng số tác giả là số nguyên từ 1 đến ${mostAuthors}.`
      : authors === 1 && declaration.role === 'CO_AUTHOR' && 'Công trình một tác giả thì bạn là tác giả chính.',
    file: (file !== null || !hasEvidence) && findPdfProblem(file),
  });
}

export function declarationBody(declaration: Declaration, file: File | null, version?: string): FormData {
  const form = new FormData();
  for (const [name, value] of Object.entries(declaration)) form.append(name, value.trim());
  if (version) form.append('version', version);
  if (file) form.append('file', file);
  return form;
}

/** Values tracked by useUnsavedForm in EditDialog, matching DeclareForm's file-by-name convention. */
export function editFormValues(declaration: Declaration, file: File | null): { declaration: Declaration; file: string | null } {
  return { declaration, file: file?.name ?? null };
}
