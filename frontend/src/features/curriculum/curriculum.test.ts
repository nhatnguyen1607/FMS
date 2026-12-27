import { describe, expect, test } from 'vitest';
import { roleLabels } from '../../shared/roles';
import { canExportSyllabuses, canSeePrograms, canSeeSyllabuses } from './curriculum-access';
import { readCurriculumAddress } from './curriculum-address';
import { describeCohorts, describeStep, groupByBlock } from './curriculum-api';
import type { CourseProgram, SyllabusVersion } from './curriculum-api';
import { checkDraft, draftBody, draftFrom, findDraftFileProblem, listOutdated, newRow, toggleLink } from './syllabus-form';
import { emptySyllabusesQuery, syllabusesExportPath, syllabusesPath } from './syllabuses-query';

const programs: CourseProgram[] = [{
  id: 'p', code: 'P', name: 'P', majorName: 'M', firstCohort: 2024,
  outcomes: [{ id: 'new', code: 'PLO1', content: 'Mới', isCurrent: true }, { id: 'old', code: 'PLO1', content: 'Cũ', isCurrent: false }],
}];
const version = {
  changeNote: 'Đổi CLO1', outcomes: [{ code: 'CLO1', content: 'Một', links: ['new', 'old'] }, { code: 'CLO2', content: 'Hai', links: [] }],
} as unknown as SyllabusVersion;
const pdf = new File(['%PDF'], 'de-cuong.pdf');

test('the Vice Dean for research sees neither, a Lecturer only the syllabuses', () => {
  expect([canSeePrograms, canSeeSyllabuses].map(can => can({ role: 'ViceDean', portfolio: 'research' }))).toEqual([false, false]);
  expect([canSeePrograms, canSeeSyllabuses].map(can => can({ role: 'Lecturer', portfolio: null }))).toEqual([false, true]);
  expect([canSeePrograms, canSeeSyllabuses].map(can => can({ role: 'ViceDean', portfolio: 'training' }))).toEqual([true, true]);
});

test('an address with a wrong id opens the list', () => {
  expect(readCurriculumAddress('/programs/abc')).toEqual({ area: 'programs', id: null });
  expect(readCurriculumAddress('/syllabuses/')).toEqual({ area: 'syllabuses', id: null });
  expect(readCurriculumAddress('/courses')).toBeNull();
});

test('the filters are part of the address of the list', () => {
  expect(syllabusesPath({ ...emptySyllabusesQuery, status: 'RETURNED' })).toBe('/syllabuses?status=RETURNED&page=1&pageSize=20');
  expect(syllabusesExportPath({ ...emptySyllabusesQuery, status: 'RETURNED', page: 2 })).toBe('/syllabuses/export?status=RETURNED');
  expect((['Admin', 'Dean', 'ViceDean', 'DepartmentHead', 'Secretary', 'Lecturer'] as const).filter(canExportSyllabuses)).toEqual(['Secretary']);
});

test('describes cohorts and steps', () => {
  expect(describeCohorts({ firstCohort: 2024, lastCohort: null })).toBe('Từ 2024');
  expect(describeCohorts({ firstCohort: 2024, lastCohort: 2024 })).toBe('2024');
  expect(describeCohorts({ firstCohort: 2024, lastCohort: 2026 })).toBe('2024 đến 2026');
  expect(describeStep({ action: 'syllabus.returned', step: 'HEAD_REVIEW' })).toBe(`${roleLabels.DepartmentHead} trả lại`);
  expect(describeStep({ action: 'syllabus.approved', step: 'DEAN_REVIEW' })).toBe(`${roleLabels.Dean} duyệt`);
});

test('groups the courses of a programme by block and keeps the order', () => {
  const course = (code: string, knowledgeBlock: string) => ({ code, name: code, credits: 3, departmentName: 'B', knowledgeBlock, plannedSemester: null });
  expect(groupByBlock([course('A', 'Cơ sở'), course('B', 'Chuyên ngành'), course('C', 'Cơ sở')]).map(({ block, courses }) => [block, courses.length]))
    .toEqual([['Cơ sở', 2], ['Chuyên ngành', 1]]);
});

describe('the draft', () => {
  test('starts with one empty outcome, or with the earlier version without links that no longer apply', () => {
    expect(draftFrom(undefined, programs, false).rows).toEqual([{ key: 1, code: 'CLO1', content: '', links: [] }]);
    const next = draftFrom(version, programs, false);
    expect(next.changeNote).toBe('');
    expect(next.rows.map(row => row.links)).toEqual([['new'], []]);
    expect(draftFrom(version, programs, true).changeNote).toBe('Đổi CLO1');
  });

  test('says which links no longer apply', () => {
    expect(listOutdated(version, programs)).toEqual(['CLO1: PLO1']);
  });

  test('a new outcome gets a code that is still free', () => {
    const rows = [{ key: 4, code: 'CLO2', content: '', links: [] }];
    expect(newRow(rows)).toMatchObject({ key: 5, code: 'CLO3' });
  });

  test('a link is switched on and off', () => {
    const row = newRow([]);
    expect(toggleLink(row, 'a').links).toEqual(['a']);
    expect(toggleLink(toggleLink(row, 'a'), 'a').links).toEqual([]);
  });

  test('finds what is missing', () => {
    const good = draftFrom(version, programs, true);
    expect(checkDraft(good, 1)).toEqual({});
    expect(findDraftFileProblem(pdf, false)).toBe('');
    expect(findDraftFileProblem(null, false)).toContain('PDF');
    expect(findDraftFileProblem(null, true)).toBe('');
    expect(checkDraft({ ...good, changeNote: ' ' }, 2).changeNote).toContain('nội dung thay đổi');
    const [first] = good.rows;
    expect(checkDraft({ ...good, rows: [{ ...first, content: ' ' }] }, 1)[`content-${first.key}`]).toContain('CLO1 chưa có nội dung');
    expect(checkDraft({ ...good, rows: [{ ...first, code: ' ' }] }, 1)[`code-${first.key}`]).toContain('cần có mã');
    const sameCodes = good.rows.map(row => ({ ...row, code: 'clo1' }));
    expect(checkDraft({ ...good, rows: sameCodes }, 1)).toEqual({ [`code-${sameCodes[1].key}`]: 'Mỗi mã CLO chỉ được dùng một lần.' });
    expect(Object.keys(checkDraft({ changeNote: '', rows: [{ ...first, code: '', content: '' }] }, 2))).toHaveLength(3);
  });

  test('is sent as one form without the keys of the rows', () => {
    const body = draftBody(draftFrom(version, programs, true), pdf, 'v1');
    expect(JSON.parse(body.get('outcomes') as string)).toEqual([{ code: 'CLO1', content: 'Một', links: ['new'] }, { code: 'CLO2', content: 'Hai', links: [] }]);
    expect([body.get('version'), (body.get('file') as File).name]).toEqual(['v1', 'de-cuong.pdf']);
  });
});
