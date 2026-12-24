import { describe, expect, test } from 'vitest';
import { userInitials } from './user-initials';

describe('userInitials', () => {
  test('ignores bracketed text and non-letters', () => {
    expect(userInitials('Trưởng khoa KHMT (mẫu)')).toBe('KK');
    expect(userInitials('Trưởng khoa KHMT (mẫu) - 2026')).toBe('KK');
    expect(userInitials('Nguyễn Văn A [demo]')).toBe('VA');
  });

  test('uses the last two words in Vietnamese uppercase', () => {
    expect(userInitials('Nguyễn Minh Anh')).toBe('MA');
    expect(userInitials('Đặng Nhật Linh')).toBe('NL');
    expect(userInitials('Lê Đức')).toBe('LĐ');
  });

  test('handles one-word names', () => {
    expect(userInitials('Admin')).toBe('A');
    expect(userInitials('đức')).toBe('Đ');
    expect(userInitials('Nam (mẫu)')).toBe('N');
  });

  test('returns empty string for empty, whitespace, non-letter, or bracket-only names', () => {
    expect(userInitials('')).toBe('');
    expect(userInitials('   ')).toBe('');
    expect(userInitials('(mẫu)')).toBe('');
    expect(userInitials('123 - !')).toBe('');
  });
});
