import { describe, expect, test } from 'vitest';
import { isOutdatedError, readVersionConflict } from './version-conflict';

const outdated = 'Dữ liệu vừa được người khác thay đổi. Hãy tải lại trang rồi thử lại.';
const refused = { sentVersion: 'v1', reloadedFrom: undefined, version: 'v1', error: outdated, loading: false };

describe('version conflicts', () => {
  test('recognises the refusals that a new version solves', () => {
    expect(isOutdatedError(outdated)).toBe(true);
    expect(isOutdatedError('Bản phân công đã thay đổi sau khi bạn mở. Hãy tải lại trang và xem lại trước khi thao tác tiếp.')).toBe(true);
    expect(isOutdatedError('Giảng viên đang trùng lịch.')).toBe(false);
  });

  test('ignores an error from before the form was sent', () => {
    expect(readVersionConflict({ ...refused, sentVersion: undefined })).toEqual({ kind: 'none' });
    expect(readVersionConflict({ ...refused, error: '' })).toEqual({ kind: 'none' });
  });

  test('offers the new state only for an outdated version', () => {
    expect(readVersionConflict({ ...refused, error: 'Trùng lịch.' })).toEqual({ kind: 'error', message: 'Trùng lịch.' });
    expect(readVersionConflict(refused)).toEqual({ kind: 'conflict', message: outdated });
  });

  test('stays until the new version has arrived, also for a record without a version', () => {
    expect(readVersionConflict({ ...refused, reloadedFrom: 'v1', loading: true })).toEqual({ kind: 'conflict', message: outdated });
    expect(readVersionConflict({ ...refused, reloadedFrom: 'v1' })).toEqual({ kind: 'conflict', message: outdated });
    expect(readVersionConflict({ ...refused, reloadedFrom: 'v1', version: 'v2' })).toEqual({ kind: 'reloaded' });
    expect(readVersionConflict({ ...refused, sentVersion: null, version: null })).toEqual({ kind: 'conflict', message: outdated });
    expect(readVersionConflict({ ...refused, sentVersion: null, reloadedFrom: null })).toEqual({ kind: 'reloaded' });
  });
});
