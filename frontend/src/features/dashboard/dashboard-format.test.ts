import { describe, expect, test } from 'vitest';
import { dateText, dateTimeText, numberText, percent, percentText, progressText, rateText } from './dashboard-format';

describe('dashboard formatting', () => {
  test('groups thousands and rounds to at most one decimal in Vietnamese', () => {
    expect(numberText(1234.56)).toBe('1.234,6');
    expect(numberText(1234)).toBe('1.234');
  });

  test('shows a dash for a zero total and formats a calculated percentage', () => {
    expect(percent(3, 0)).toBeNull();
    expect(percentText(3, 0)).toBe('—');
    expect(percentText(1, 3)).toBe('33,3%');
    expect(percentText(0, 3)).toBe('0%');
  });

  test('shows completed work against its target and a count against its total', () => {
    expect(progressText({ completed: 1234.5, target: 2000 })).toBe('1.234,5 / 2.000');
    expect(rateText({ count: 1234, total: 2000 })).toBe('1.234 / 2.000');
  });

  test('shows the next day and local time in Asia/Ho_Chi_Minh', () => {
    const utcTime = '2026-01-31T18:05:00Z';

    expect(dateText(utcTime)).toBe('1/2/26');
    expect(dateTimeText(utcTime)).toBe('01:05 1/2/26');
  });
});
