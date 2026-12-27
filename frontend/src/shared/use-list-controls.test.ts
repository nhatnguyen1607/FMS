import { afterEach, describe, expect, test, vi } from 'vitest';
import { scheduleSearch } from './use-list-controls';

afterEach(() => vi.useRealTimers());

describe('scheduleSearch', () => {
  test('does nothing when the text already matches the applied search', () => {
    const onApply = vi.fn();
    const onReject = vi.fn();
    expect(scheduleSearch('an', 'an', onApply, onReject)).toBeUndefined();
    expect(onApply).not.toHaveBeenCalled();
    expect(onReject).not.toHaveBeenCalled();
  });

  test('waits for the typing delay before applying the search text', () => {
    vi.useFakeTimers();
    const onApply = vi.fn();
    const onReject = vi.fn();

    const cancel = scheduleSearch('a', '', onApply, onReject);
    vi.advanceTimersByTime(299);
    expect(onApply).not.toHaveBeenCalled();
    cancel?.();

    scheduleSearch('an', '', onApply, onReject);
    vi.advanceTimersByTime(299);
    expect(onApply).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(onApply).toHaveBeenCalledExactlyOnceWith('an');
    expect(onReject).not.toHaveBeenCalled();
  });

  test('restores the applied text when the change is rejected', () => {
    vi.useFakeTimers();
    const onApply = vi.fn(() => false);
    const onReject = vi.fn();

    scheduleSearch('binh', 'an', onApply, onReject);
    vi.advanceTimersByTime(300);

    expect(onApply).toHaveBeenCalledExactlyOnceWith('binh');
    expect(onReject).toHaveBeenCalledExactlyOnceWith('an');
  });
});
