import { describe, expect, test } from 'vitest';
import { hasWarning, needsReason } from './teaching-api';
import type { Section, SectionLecturer } from './teaching-api';

function section(id: string, lecturer: Partial<SectionLecturer> | null): Section {
  return {
    id, classCode: id, studentCount: 40, language: 'VI', classType: 'STANDARD', convertedHours: null, sessions: [],
    course: { id: 'c', code: 'C', name: 'Course', credits: 3, majorId: null, majorName: null },
    lecturer: lecturer && {
      id: 'l1', name: 'A', inDepartment: true, majorFit: 'MATCH', overloaded: false, overloadReason: null,
      hoursVisible: true, missingHours: null, ...lecturer,
    },
  };
}

describe('needsReason', () => {
  test('asks once for each lecturer above the limit', () => {
    const open = section('1', { overloaded: true });
    const explained = section('2', { overloaded: true, overloadReason: 'Thiếu người' });
    expect(needsReason(open, [open])).toBe(true);
    expect(needsReason(open, [open, explained])).toBe(false);
    expect(needsReason(open, [open, section('3', { id: 'l2', overloaded: true, overloadReason: 'Khác' })])).toBe(true);
  });

  test('does not ask below the limit or without a lecturer', () => {
    expect(needsReason(section('1', {}), [])).toBe(false);
    expect(needsReason(section('1', null), [])).toBe(false);
  });
});

test('an unknown major is not a warning', () => {
  expect(hasWarning(section('1', { majorFit: 'UNKNOWN' }))).toBe(false);
  expect(hasWarning(section('1', { majorFit: 'MISMATCH' }))).toBe(true);
  expect(hasWarning(section('1', { overloaded: true }))).toBe(true);
});
