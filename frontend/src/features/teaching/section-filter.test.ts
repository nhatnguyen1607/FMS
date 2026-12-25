import { expect, test } from 'vitest';
import { emptySectionFilter, filterSections } from './section-filter';
import type { Section } from './teaching-api';

function section(classCode: string, weekday: number, lecturer: string | null, overloaded = false): Section {
  return {
    id: classCode, classCode, studentCount: 40, language: 'VI', classType: 'STANDARD', convertedHours: null,
    course: { id: 'c', code: 'CSDL', name: 'Cơ sở dữ liệu', credits: 3, majorId: null, majorName: null },
    sessions: [{ weekday, firstPeriod: 1, lastPeriod: 3, room: 'A1' }],
    lecturer: lecturer === null ? null : {
      id: lecturer, name: lecturer, inDepartment: true, majorFit: 'MATCH', overloaded, overloadReason: null, hoursVisible: false, missingHours: null, clash: null,
    },
  };
}

const sections = [section('K1', 1, 'Đỗ An'), section('K2', 2, null), section('K3', 2, 'Lê Bình', true)];
const codes = (changes: Partial<typeof emptySectionFilter>) =>
  filterSections(sections, { ...emptySectionFilter, ...changes }).map(({ classCode }) => classCode);

test('finds by class, course and lecturer, whatever the letter case', () => {
  expect(codes({ search: 'k2' })).toEqual(['K2']);
  expect(codes({ search: 'đỗ' })).toEqual(['K1']);
  expect(codes({ search: 'cơ sở' })).toEqual(['K1', 'K2', 'K3']);
});

test('combines the day and the state', () => {
  expect(codes({ weekday: '2' })).toEqual(['K2', 'K3']);
  expect(codes({ weekday: '2', state: 'unassigned' })).toEqual(['K2']);
  expect(codes({ state: 'warning' })).toEqual(['K3']);
});
