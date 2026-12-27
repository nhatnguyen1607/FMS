import { describe, expect, test } from 'vitest';
import type { Problems } from '../../shared/form-problems';
import {
  canExportNotebook,
  canFilterByFaculty,
  canFilterGradesByDepartment,
  canSeeClasses,
  canSeeGrades,
  canSeeNotebook,
  canSeeResults,
  canSeeScholarships,
  canSeeWarnings,
  canWriteEntry,
} from './advising-access';
import { advisingAddress, readAdvisingAddress } from './advising-address';
import {
  bucketPercentages,
  describeClassWarnings,
  describeWarningLevel,
  formatAdviserPeriod,
  formatCounselled,
  formatFileSize,
  formatScore,
  formatStatusDetails,
  formatSummaryValue,
  groupScholarships,
  warningsSemesterOf,
} from './advising-api';
import type { ScholarshipItem } from './advising-api';
import {
  emptyEntryDraft,
  entryDraftOf,
  entryFormBody,
  checkEntry,
  isEntryDirty,
} from './advising-form';
import {
  classDetailPath,
  classEntriesPath,
  classesPath,
  classStudentsResultsPath,
  courseGradesPath,
  emptyClassesQuery,
  emptyEntriesQuery,
  emptyGradesQuery,
  emptyResultsQuery,
  emptyScholarshipsQuery,
  entriesExportPath,
  entriesPath,
  gradesPath,
  hasActiveResultsFilters,
  isInvalidDateRange,
  resultsPath,
  scholarshipsPath,
  studentEntriesPath,
  toggleClassesAdviser,
  toggleEntriesKind,
  toggleGradesHighFailure,
  toggleResultsGroup,
} from './advising-query';

const firstOf = (problems: Problems): string => Object.values(problems)[0] ?? '';

const sampleId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e01';
const semesterId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e02';
const studentId = '7b0c3d52-6a1e-4f0b-9c58-0a4f5f2d1e03';

describe('advising access', () => {
  const dean = { role: 'Dean', portfolio: null } as const;
  const training = { role: 'ViceDean', portfolio: 'training' } as const;
  const research = { role: 'ViceDean', portfolio: 'research' } as const;
  const facilities = { role: 'ViceDean', portfolio: 'facilities' } as const;
  const noPortfolio = { role: 'ViceDean', portfolio: null } as const;
  const secretary = { role: 'Secretary', portfolio: null } as const;
  const head = { role: 'DepartmentHead', portfolio: null } as const;
  const lecturer = { role: 'Lecturer', portfolio: null } as const;
  const admin = { role: 'Admin', portfolio: null } as const;

  test('checks role and portfolio permissions', () => {
    expect([dean, training, secretary, head, lecturer, admin].every(canSeeClasses)).toBe(true);
    expect([research, facilities, noPortfolio].some(canSeeClasses)).toBe(false);

    expect([dean, training, secretary, head, lecturer, admin].every(canSeeNotebook)).toBe(true);
    expect([research, facilities, noPortfolio].some(canSeeNotebook)).toBe(false);

    expect([dean, training, secretary, lecturer].every(canSeeResults)).toBe(true);
    expect([head, admin, research, facilities, noPortfolio].some(canSeeResults)).toBe(false);

    expect([dean, training, secretary, lecturer, head].every(canSeeWarnings)).toBe(true);
    expect([admin, research, facilities, noPortfolio].some(canSeeWarnings)).toBe(false);

    expect([dean, training, secretary, lecturer].every(canSeeScholarships)).toBe(true);
    expect([head, admin, research, facilities, noPortfolio].some(canSeeScholarships)).toBe(false);

    expect([dean, training, secretary, head].every(canSeeGrades)).toBe(true);
    expect([lecturer, admin, research, facilities, noPortfolio].some(canSeeGrades)).toBe(false);

    expect([dean, training, secretary].every(canFilterGradesByDepartment)).toBe(true);
    expect([head, lecturer, admin, research].some(canFilterGradesByDepartment)).toBe(false);

    expect(canWriteEntry(lecturer)).toBe(true);
    expect([dean, training, secretary, head, admin].some(canWriteEntry)).toBe(false);

    expect([dean, secretary].every(canExportNotebook)).toBe(true);
    expect([training, head, lecturer, admin].some(canExportNotebook)).toBe(false);

    expect(canFilterByFaculty(admin)).toBe(true);
    expect([dean, training, secretary, head, lecturer].some(canFilterByFaculty)).toBe(false);
  });
});

describe('advising addresses', () => {
  test('reads and builds all advising addresses including grade semester query', () => {
    expect(readAdvisingAddress('/student-classes')).toEqual({ area: 'student-classes', id: null });
    expect(readAdvisingAddress(`/student-classes/${sampleId}`)).toEqual({ area: 'student-classes', id: sampleId });
    expect(readAdvisingAddress('/student-classes/invalid')).toEqual({ area: 'student-classes', id: null });
    expect(readAdvisingAddress('/student-results')).toEqual({ area: 'student-results', id: null });
    expect(readAdvisingAddress(`/student-results/${sampleId}/`)).toEqual({ area: 'student-results', id: sampleId });
    expect(readAdvisingAddress('/scholarships')).toEqual({ area: 'scholarships' });
    expect(readAdvisingAddress('/scholarships/')).toEqual({ area: 'scholarships' });
    expect(readAdvisingAddress('/scholarships/extra')).toEqual({ area: 'scholarships' });
    expect(readAdvisingAddress('/grades')).toEqual({ area: 'grades', courseId: null, semesterId: null });
    expect(readAdvisingAddress(`/grades/${sampleId}`)).toEqual({ area: 'grades', courseId: sampleId, semesterId: null });
    expect(readAdvisingAddress(`/grades/${sampleId}`, `?semesterId=${semesterId}`))
      .toEqual({ area: 'grades', courseId: sampleId, semesterId });
    expect(readAdvisingAddress(`/grades/${sampleId}`, `?semesterId=not-a-uuid`))
      .toEqual({ area: 'grades', courseId: sampleId, semesterId: null });
    expect(readAdvisingAddress('/advising-notes')).toEqual({ area: 'advising-notes', id: null });
    expect(readAdvisingAddress(`/advising-notes/${sampleId}`)).toEqual({ area: 'advising-notes', id: sampleId });
    expect(readAdvisingAddress('/other')).toBeNull();

    expect(advisingAddress({ area: 'student-classes', id: null })).toBe('/student-classes');
    expect(advisingAddress({ area: 'student-classes', id: sampleId })).toBe(`/student-classes/${sampleId}`);
    expect(advisingAddress({ area: 'student-results', id: sampleId })).toBe(`/student-results/${sampleId}`);
    expect(advisingAddress({ area: 'scholarships' })).toBe('/scholarships');
    expect(advisingAddress({ area: 'grades', courseId: null, semesterId: null })).toBe('/grades');
    expect(advisingAddress({ area: 'grades', courseId: sampleId, semesterId: null })).toBe(`/grades/${sampleId}`);
    expect(advisingAddress({ area: 'grades', courseId: sampleId, semesterId }))
      .toBe(`/grades/${sampleId}?semesterId=${semesterId}`);
    expect(advisingAddress({ area: 'advising-notes', id: sampleId })).toBe(`/advising-notes/${sampleId}`);
  });
});

describe('advising queries', () => {
  test('builds list, detail, and export paths and toggles filters', () => {
    expect(classesPath(emptyClassesQuery)).toBe('/advising/classes?page=1&pageSize=20');
    expect(classesPath({ ...emptyClassesQuery, semesterId, withoutAdviser: 'true', search: '22IT1' }))
      .toBe(`/advising/classes?search=22IT1&semesterId=${semesterId}&withoutAdviser=true&page=1&pageSize=20`);
    expect(classesPath({ ...emptyClassesQuery, warned: 'true' }))
      .toBe('/advising/classes?warned=true&page=1&pageSize=20');
    expect(toggleClassesAdviser(emptyClassesQuery, 'true')).toBe('true');
    expect(toggleClassesAdviser({ ...emptyClassesQuery, withoutAdviser: 'true' }, 'true')).toBe('');
    expect(classDetailPath(sampleId, '')).toBe(`/advising/classes/${sampleId}`);
    expect(classDetailPath(sampleId, semesterId)).toBe(`/advising/classes/${sampleId}?semesterId=${semesterId}`);

    expect(resultsPath(emptyResultsQuery)).toBe('/advising/students?status=STUDYING&page=1&pageSize=20');
    expect(resultsPath({ ...emptyResultsQuery, classId: sampleId, warned: 'true', status: 'EXPELLED' }))
      .toBe(`/advising/students?classId=${sampleId}&status=EXPELLED&warned=true&page=1&pageSize=20`);
    expect(resultsPath({ ...emptyResultsQuery, status: 'GRADUATED' }))
      .toBe('/advising/students?status=GRADUATED&page=1&pageSize=20');
    expect(resultsPath({ ...emptyResultsQuery, status: 'ALL' }))
      .toBe('/advising/students?status=ALL&page=1&pageSize=20');
    expect(hasActiveResultsFilters(emptyResultsQuery)).toBe(false);
    expect(hasActiveResultsFilters({ ...emptyResultsQuery, status: 'ALL' })).toBe(true);
    expect(hasActiveResultsFilters({ ...emptyResultsQuery, status: 'EXPELLED' })).toBe(true);
    expect(hasActiveResultsFilters({ ...emptyResultsQuery, search: '   ' })).toBe(false);
    expect(toggleResultsGroup(emptyResultsQuery, { warned: 'true' })).toEqual({ warned: 'true', failed: '' });
    expect(toggleResultsGroup({ ...emptyResultsQuery, warned: 'true' }, { warned: 'true' })).toEqual({ warned: '', failed: '' });
    expect(classStudentsResultsPath(sampleId, semesterId, 2))
      .toBe(`/advising/students?classId=${sampleId}&semesterId=${semesterId}&page=2&pageSize=20`);

    expect(scholarshipsPath(emptyScholarshipsQuery)).toBe('/advising/scholarships?page=1&pageSize=20');
    expect(scholarshipsPath({
      ...emptyScholarshipsQuery,
      semesterId,
      classId: sampleId,
      cohort: '2023',
      rank: 'Giỏi',
      search: 'SV01',
      page: 2,
    })).toBe(`/advising/scholarships?search=SV01&semesterId=${semesterId}&classId=${sampleId}&cohort=2023&rank=Gi%E1%BB%8Fi&page=2&pageSize=20`);

    expect(gradesPath(emptyGradesQuery)).toBe('/advising/grades?page=1&pageSize=20');
    expect(gradesPath({ ...emptyGradesQuery, highFailure: 'true', departmentId: sampleId }))
      .toBe(`/advising/grades?departmentId=${sampleId}&highFailure=true&page=1&pageSize=20`);
    expect(toggleGradesHighFailure(emptyGradesQuery)).toBe('true');
    expect(toggleGradesHighFailure({ ...emptyGradesQuery, highFailure: 'true' })).toBe('');
    expect(courseGradesPath(sampleId, null)).toBe(`/advising/grades/${sampleId}`);
    expect(courseGradesPath(sampleId, semesterId)).toBe(`/advising/grades/${sampleId}?semesterId=${semesterId}`);

    expect(entriesPath(emptyEntriesQuery)).toBe('/advising/entries?page=1&pageSize=20');
    expect(entriesPath({ ...emptyEntriesQuery, kind: 'COUNSELLING', from: '2026-12-01', to: '2026-12-26' }))
      .toBe('/advising/entries?kind=COUNSELLING&from=2026-12-01&to=2026-12-26&page=1&pageSize=20');
    expect(entriesExportPath({ ...emptyEntriesQuery, kind: 'CLASS_MEETING' }))
      .toBe('/advising/entries/export?kind=CLASS_MEETING');
    expect(entriesExportPath(emptyEntriesQuery)).toBe('/advising/entries/export');
    expect(isInvalidDateRange({ from: '2026-12-26', to: '2026-12-01' })).toBe(true);
    expect(entriesPath({ ...emptyEntriesQuery, from: '2026-12-26', to: '2026-12-01' })).toBeNull();
    expect(entriesExportPath({ ...emptyEntriesQuery, from: '2026-12-26', to: '2026-12-01' })).toBeNull();
    expect(toggleEntriesKind(emptyEntriesQuery, 'CLASS_MEETING')).toBe('CLASS_MEETING');
    expect(toggleEntriesKind({ ...emptyEntriesQuery, kind: 'CLASS_MEETING' }, 'CLASS_MEETING')).toBe('');
    expect(classEntriesPath(sampleId, 1)).toBe(`/advising/entries?classId=${sampleId}&page=1&pageSize=20`);
    expect(studentEntriesPath(studentId, 2)).toBe(`/advising/entries?studentId=${studentId}&page=2&pageSize=20`);
  });
});

describe('advising wording helpers', () => {
  test('formats warnings, missing values, periods, file sizes and histogram percentages', () => {
    const sem = { id: semesterId, code: '20261' };
    expect(describeClassWarnings(null, true)).toEqual({ text: 'Chưa nhận danh sách', tone: 'muted' });
    expect(describeClassWarnings(null, false)).toEqual({ text: '—', tone: 'muted' });
    expect(describeClassWarnings({ semester: sem, warned: 0 }, false))
      .toEqual({ text: 'Không có', tone: 'muted' });
    expect(describeClassWarnings({ semester: sem, warned: 3 }, false))
      .toEqual({ text: '3', tone: 'warning' });

    expect(formatCounselled(5, 40)).toBe('5/40');
    expect(formatStatusDetails({ decidedOn: null, semester: null })).toBeNull();
    expect(formatStatusDetails({ decidedOn: '2026-06-26', semester: { id: semesterId, code: '20252' } }))
      .toBe('26/06/2026 · Học kỳ 2, 2025–2026');
    expect(formatStatusDetails({ decidedOn: '2026-06-26', semester: null })).toBe('26/06/2026');
    expect(formatScore(8.2)).toBe('8,20');
    expect(formatScore(8.71)).toBe('8,71');

    expect(warningsSemesterOf([{ warnings: null }, { warnings: { semester: sem, warned: 1 } }])).toEqual(sem);
    expect(warningsSemesterOf([{ warnings: null }])).toBeNull();

    expect(describeWarningLevel(null)).toEqual({ text: 'Chưa có', tone: 'muted' });
    expect(describeWarningLevel(0)).toEqual({ text: 'Không có', tone: 'success' });
    expect(describeWarningLevel(1)).toEqual({ text: 'Cảnh báo mức 1', tone: 'warning' });
    expect(describeWarningLevel(2)).toEqual({ text: 'Cảnh báo mức 2', tone: 'danger' });

    expect(formatSummaryValue(null)).toBe('Chưa có');
    expect(formatSummaryValue(3)).toBe('3');
    expect(formatAdviserPeriod('2025-09-01', null, '2026-12-26')).toBe('Từ 01/09/2025 đến nay');
    expect(formatAdviserPeriod('2027-09-01', null, '2026-12-26')).toBe('Từ 01/09/2027');
    expect(formatAdviserPeriod('2025-09-01', '2026-08-31', '2026-12-26')).toBe('01/09/2025 – 31/08/2026');
    expect(formatFileSize(512)).toBe('512 B');
    expect(formatFileSize(2048)).toBe('2 KB');
    expect(bucketPercentages([0, 2, 4, 1])).toEqual([0, 50, 100, 25]);
    expect(bucketPercentages([0, 0])).toEqual([0, 0]);
  });
  test('groups consecutive scholarship rows by cohort and program in file order', () => {
    const makeRow = (id: string, cohort: number, program: string, number: number): ScholarshipItem => ({
      id,
      cohort,
      program,
      number,
      student: { id: `${id}-sv`, code: `SV-${id}`, name: `Sinh viên ${id}` },
      classCode: '23IT1',
      averageScore: 8.5,
      conductScore: 90,
      rank: 'Giỏi',
      note: null,
    });
    const groups = groupScholarships([
      makeRow('1', 2023, 'Hệ kỹ sư (2023-2028)', 1),
      makeRow('2', 2023, 'Hệ kỹ sư (2023-2028)', 2),
      makeRow('3', 2023, 'Hệ cử nhân (2023-2027)', 1),
      makeRow('4', 2024, 'Hệ kỹ sư (2024-2029)', 1),
    ]);
    expect(groups.map(group => ({
      cohort: group.cohort,
      programs: group.programs.map(program => ({
        program: program.program,
        ids: program.items.map(item => item.id),
      })),
    }))).toEqual([
      {
        cohort: 2023,
        programs: [
          { program: 'Hệ kỹ sư (2023-2028)', ids: ['1', '2'] },
          { program: 'Hệ cử nhân (2023-2027)', ids: ['3'] },
        ],
      },
      {
        cohort: 2024,
        programs: [
          { program: 'Hệ kỹ sư (2024-2029)', ids: ['4'] },
        ],
      },
    ]);
    expect(groupScholarships([])).toEqual([]);
  });
});

describe('advising entry form', () => {
  const today = '2026-12-26';
  const student = { id: studentId, code: 'MAU-SV01', name: 'Sinh viên mẫu 01' };

  test('detects unsaved changes including text, student, chosen file and removing a file', () => {
    const initial = emptyEntryDraft(today, { classId: sampleId, kind: 'COUNSELLING', student });
    expect(isEntryDirty(initial, { ...initial }, null, false)).toBe(false);
    expect(isEntryDirty(initial, { ...initial, content: 'Có sửa' }, null, false)).toBe(true);
    expect(isEntryDirty(initial, { ...initial, followUp: 'Theo dõi' }, null, false)).toBe(true);
    expect(isEntryDirty(initial, { ...initial, student: { ...student, id: sampleId } }, null, false)).toBe(true);
    expect(isEntryDirty(initial, { ...initial, student: null }, null, false)).toBe(true);
    expect(isEntryDirty(initial, initial, { name: 'bien-ban.pdf', size: 1200 }, false)).toBe(true);
    expect(isEntryDirty(initial, initial, null, true)).toBe(true);
  });

  test('validates required fields, future day, counselling student, followUp and PDF', () => {
    expect(firstOf(checkEntry(emptyEntryDraft(today), today, null))).toBe('Hãy chọn lớp sinh viên.');
    const meeting = {
      ...emptyEntryDraft(today, { classId: sampleId, kind: 'CLASS_MEETING' }),
      content: 'Họp lớp đầu kỳ về kế hoạch học tập',
    };
    expect(firstOf(checkEntry(meeting, today, null))).toBe('');
    expect(firstOf(checkEntry({ ...meeting, heldOn: '2026-12-27' }, today, null)))
      .toBe('Ngày ghi nhận không được sau hôm nay.');
    expect(firstOf(checkEntry({ ...meeting, content: 'x' }, today, null))).toContain('Nội dung');
    expect(firstOf(checkEntry({ ...meeting, followUp: 'x' }, today, null))).toContain('Hướng xử lý');
    expect(firstOf(checkEntry(meeting, today, { name: 'notes.docx', size: 100 }))).toBe('Tệp phải là PDF.');

    const counselling = {
      ...meeting,
      kind: 'COUNSELLING' as const,
      student: null,
    };
    expect(firstOf(checkEntry(counselling, today, null))).toBe('Hãy chọn sinh viên thuộc lớp.');
    expect(firstOf(checkEntry({ ...counselling, student }, today, null))).toBe('');
  });

  test('builds FormData payloads for create and edit', () => {
    const meeting = {
      classId: sampleId,
      kind: 'CLASS_MEETING' as const,
      heldOn: today,
      student,
      content: '  Họp lớp định kỳ  ',
      followUp: '  Theo dõi chuyên cần  ',
    };
    const createBody = entryFormBody(meeting, { mode: 'create', file: null });
    expect(createBody.get('classId')).toBe(sampleId);
    expect(createBody.get('kind')).toBe('CLASS_MEETING');
    expect(createBody.get('heldOn')).toBe(today);
    expect(createBody.get('studentId')).toBeNull();
    expect(createBody.get('content')).toBe('Họp lớp định kỳ');
    expect(createBody.get('followUp')).toBe('Theo dõi chuyên cần');
    expect(createBody.get('version')).toBeNull();

    const editBody = entryFormBody(
      entryDraftOf({
        class: { id: sampleId, code: '22IT1' },
        kind: 'COUNSELLING',
        heldOn: '2026-12-20',
        student,
        content: 'Tư vấn kế hoạch học tập',
        followUp: null,
      }),
      { mode: 'edit', file: null, removeFile: true, version: 'v2' },
    );
    expect(editBody.get('classId')).toBeNull();
    expect(editBody.get('kind')).toBeNull();
    expect(editBody.get('studentId')).toBe(studentId);
    expect(editBody.get('followUp')).toBeNull();
    expect(editBody.get('version')).toBe('v2');
    expect(editBody.get('removeFile')).toBe('true');
  });
});
