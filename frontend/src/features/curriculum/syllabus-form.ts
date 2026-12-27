import { listProblems } from '../../shared/form-problems';
import type { Problems } from '../../shared/form-problems';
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

/** The problems of the texts. Those of a course outcome are kept by its key, for example `code-2`. */
export function checkDraft({ changeNote, rows }: SyllabusDraft, versionNo: number): Problems {
  const codes = rows.map(row => row.code.trim().toLowerCase());
  return listProblems({
    changeNote: versionNo > 1 && !changeNote.trim() && 'Hãy ghi nội dung thay đổi so với phiên bản trước.',
    ...Object.fromEntries(rows.flatMap((row, index) => [
      [`code-${row.key}`, !codes[index] ? 'Mỗi CLO cần có mã. Hãy xóa dòng không dùng.' : codes.indexOf(codes[index]) < index && 'Mỗi mã CLO chỉ được dùng một lần.'],
      [`content-${row.key}`, !row.content.trim() && `${row.code.trim() || 'CLO này'} chưa có nội dung. Hãy nhập nội dung hoặc xóa dòng không dùng.`],
    ])),
  });
}

/** A version that is corrected keeps its file when no other one is chosen. */
export const findDraftFileProblem = (file: File | null, hasFile: boolean): string => file || !hasFile ? findPdfProblem(file) : '';

export function draftBody({ changeNote, rows }: SyllabusDraft, file: File | null, version?: string): FormData {
  const form = new FormData();
  form.append('changeNote', changeNote.trim());
  form.append('outcomes', JSON.stringify(rows.map(({ code, content, links }) => ({ code: code.trim(), content: content.trim(), links }))));
  if (version) form.append('version', version);
  if (file) form.append('file', file);
  return form;
}
