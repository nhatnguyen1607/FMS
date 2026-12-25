import { expect, test } from 'vitest';
import { checkCouncil, checkDates, checkDraftFile, dateTimeValue, decimalText, readDecimal } from './thesis-forms';

test('reads numbers with a comma or a point and refuses the rest', () => {
  expect(['8', '8,5', ' 7.25 ', '10', '0'].map(text => readDecimal(text, 10))).toEqual([8, 8.5, 7.25, 10, 0]);
  expect(['', '10,01', '-1', '8,555', '1e1', 'tám', '8,'].map(text => readDecimal(text, 10))).toEqual(Array(7).fill(null));
  expect(decimalText(7.25)).toBe('7,25');
  expect(decimalText(null)).toBe('');
});

test('asks for four dates that never go back', () => {
  expect(checkDates(['2026-09-01', '', '', ''])).toContain('đủ');
  expect(checkDates(['2026-09-01', '2026-08-31', '2026-11-01', '2026-12-01'])).toContain('sớm hơn');
  expect(checkDates(['2026-09-01', '2026-09-01', '2026-11-01', '2026-12-01'])).toBe('');
});

test('refuses a draft that the server would refuse', () => {
  expect(checkDraftFile(null)).not.toBe('');
  expect(checkDraftFile({ name: 'a.docx', size: 10 })).toContain('PDF');
  expect(checkDraftFile({ name: 'a.pdf', size: 20 * 1024 * 1024 + 1 })).toContain('20 MB');
  expect(checkDraftFile({ name: 'A.PDF', size: 20 * 1024 * 1024 })).toBe('');
});

test('allows one chair, one secretary and one role for each lecturer', () => {
  const chair = { lecturerId: '1', role: 'CHAIR' } as const;
  const secretary = { lecturerId: '2', role: 'SECRETARY' } as const;
  expect(checkCouncil('Hội đồng 1', [chair, secretary])).toBe('');
  expect(checkCouncil(' ', [chair])).toContain('tên');
  expect(checkCouncil('Hội đồng 1', [chair, { lecturerId: '', role: 'MEMBER' }])).toContain('dòng trống');
  expect(checkCouncil('Hội đồng 1', [chair, { lecturerId: '1', role: 'MEMBER' }])).toContain('một vai trò');
  expect(checkCouncil('Hội đồng 1', [secretary, { lecturerId: '3', role: 'SECRETARY' }])).toContain('một thư ký');
});

test('gives a moment to the date field and back', () => {
  const time = '2026-12-20T01:30:00.000Z';
  expect(new Date(dateTimeValue(time)).toISOString()).toBe(time);
  expect(dateTimeValue(null)).toBe('');
});
