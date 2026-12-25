import { findPdfProblem } from '../../shared/pdf-file';
import type { CourseProgram, SyllabusVersion } from './curriculum-api';

/** One course outcome as it is typed. The key only tells the rows apart. */
export type OutcomeRow = { key: number; code: string; content: string; links: string[] };
export type SyllabusDraft = { changeNote: string; rows: OutcomeRow[] };

export const mostOutcomes = 50;

export function newRow(rows: readonly OutcomeRow[]): OutcomeRow {
  const key = Math.max(0, ...rows.map(row => row.key)) + 1;
  const used = new Set(rows.map(row => row.code.trim().toLowerCase()));
  let number = rows.length + 1;
  while (used.has(`clo${number}`)) number += 1;
  return { key, code: `CLO${number}`, content: '', links: [] };
}

/** Starts from an earlier version. Links to outcomes that no longer apply are left out, because the server refuses them. */
export function draftFrom(source: SyllabusVersion | undefined, programs: readonly CourseProgram[], keepsNote: boolean): SyllabusDraft {
  if (!source) return { changeNote: '', rows: [newRow([])] };
  const current = new Set(programs.flatMap(program => program.outcomes).filter(outcome => outcome.isCurrent).map(outcome => outcome.id));
  return {
    changeNote: keepsNote ? source.changeNote ?? '' : '',
    rows: source.outcomes.map(({ code, content, links }, index) => ({ key: index + 1, code, content, links: links.filter(link => current.has(link)) })),
  };
}

/** For example "CLO1: PLO2, PLO3" for every course outcome that has a link to an outcome that no longer applies. */
export function listOutdated({ outcomes }: Pick<SyllabusVersion, 'outcomes'>, programs: readonly CourseProgram[]): string[] {
  const outdated = new Map(programs.flatMap(program => program.outcomes).filter(outcome => !outcome.isCurrent).map(outcome => [outcome.id, outcome.code]));
  return outcomes.flatMap(({ code, links }) => {
    const codes = links.flatMap(link => outdated.get(link) ?? []);
    return codes.length > 0 ? [`${code}: ${codes.join(', ')}`] : [];
  });
}

export function toggleLink(row: OutcomeRow, id: string): OutcomeRow {
  return { ...row, links: row.links.includes(id) ? row.links.filter(link => link !== id) : [...row.links, id] };
}

/** What is wrong, or an empty text. A version that is corrected keeps its file when no other one is chosen. */
export function findDraftProblem({ changeNote, rows }: SyllabusDraft, file: File | null, versionNo: number, hasFile: boolean): string {
  if (versionNo > 1 && !changeNote.trim()) return 'Hãy ghi nội dung thay đổi so với phiên bản trước.';
  if (rows.some(row => !row.code.trim())) return 'Mỗi CLO cần có mã. Hãy xóa dòng không dùng.';
  const empty = rows.filter(row => !row.content.trim()).map(row => row.code.trim());
  if (empty.length > 0) return `${empty.join(', ')} chưa có nội dung. Hãy nhập nội dung hoặc xóa dòng không dùng.`;
  if (new Set(rows.map(row => row.code.trim().toLowerCase())).size < rows.length) return 'Mỗi mã CLO chỉ được dùng một lần.';
  return file || !hasFile ? findPdfProblem(file) : '';
}

export function draftBody({ changeNote, rows }: SyllabusDraft, file: File | null, version?: string): FormData {
  const form = new FormData();
  form.append('changeNote', changeNote.trim());
  form.append('outcomes', JSON.stringify(rows.map(({ code, content, links }) => ({ code: code.trim(), content: content.trim(), links }))));
  if (version) form.append('version', version);
  if (file) form.append('file', file);
  return form;
}
