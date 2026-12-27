import { expect, test } from 'vitest';
import { checkCouncil, checkDates, checkMembers, dateTimeValue, decimalText, draftBody, readDecimal } from './thesis-forms';

test('reads numbers with a comma or a point and refuses the rest', () => {
  expect(['8', '8,5', ' 7.25 ', '10', '0'].map(text => readDecimal(text, 10))).toEqual([8, 8.5, 7.25, 10, 0]);
  expect(['', '10,01', '-1', '8,555', '1e1', 'tám', '8,'].map(text => readDecimal(text, 10))).toEqual(Array(7).fill(null));
  expect(decimalText(7.25)).toBe('7,25');
  expect(decimalText(null)).toBe('');
});

test('asks for four dates that never go back', () => {
  expect(Object.keys(checkDates(['2026-09-01', '', '', '']))).toEqual(['1', '2', '3']);
  expect(checkDates(['2026-09-01', '2026-08-31', '2026-11-01', '2026-12-01'])).toEqual({ 1: 'Hạn của mốc sau không được sớm hơn mốc trước.' });
  expect(checkDates(['2026-09-01', '2026-09-01', '2026-11-01', '2026-12-01'])).toEqual({});
});

test('allows one chair, one secretary and one role for each lecturer', () => {
  const chair = { lecturerId: '1', role: 'CHAIR' } as const;
  const secretary = { lecturerId: '2', role: 'SECRETARY' } as const;
  expect(checkMembers([chair, secretary])).toBe('');
  expect(checkMembers([chair, { lecturerId: '', role: 'MEMBER' }])).toContain('dòng trống');
  expect(checkMembers([chair, { lecturerId: '1', role: 'MEMBER' }])).toContain('một vai trò');
  expect(checkMembers([secretary, { lecturerId: '3', role: 'SECRETARY' }])).toContain('một thư ký');
});

test('shows every problem of a council at once', () => {
  const members = [{ lecturerId: '1', role: 'CHAIR' }] as const;
  expect(checkCouncil({ name: 'Hội đồng 1', day: '', time: '', members })).toEqual({});
  expect(checkCouncil({ name: 'Hội đồng 1', day: '2027-01-05', time: '08:30', members })).toEqual({});
  expect(Object.keys(checkCouncil({ name: ' ', day: '2027-01-05', time: '', members: [] }))).toEqual(['name', 'time']);
  expect(Object.keys(checkCouncil({ name: 'Hội đồng 1', day: '', time: '08:30', members }))).toEqual(['day']);
  expect(checkCouncil({ name: 'Hội đồng 1', day: '2027-01-05', time: '25:00', members }).time).toContain('23:59');
});

test('gives a moment to the date field and back', () => {
  const time = '2026-12-20T01:30:00.000Z';
  expect(new Date(dateTimeValue(time)).toISOString()).toBe(time);
  expect(dateTimeValue(null)).toBe('');
});

test('sends a draft with the version that was read', () => {
  const file = new File(['pdf'], 'draft.pdf', { type: 'application/pdf' });
  const form = draftBody(file, 'v4');
  expect(form.get('file')).toBe(file);
  expect(form.get('version')).toBe('v4');
});
