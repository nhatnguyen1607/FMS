import { describe, expect, it } from 'vitest';
import { describeDelivery, describeGrantedLecturers, listReceived } from './school-data';

const delivery = { id: '1', at: '2026-12-26T17:00:00Z', person: null, received: null, problems: [], problemCount: 0 };

describe('school data', () => {
  it('lists what came in the order FMS takes it in', () => {
    expect(listReceived({ students: 1200, faculties: 2, quotas: 0 })).toEqual([
      { label: 'Khoa', count: 2 },
      { label: 'Sinh viên', count: 1200 },
    ]);
  });

  it('says how much was saved, or that nothing was', () => {
    expect(describeDelivery({ ...delivery, received: { students: 1200, faculties: 2 } })).toBe('Đã nhận 1.202 dòng');
    expect(describeDelivery({ ...delivery, problems: ['a'], problemCount: 130 })).toBe('Chưa lưu dòng nào vì có 130 lỗi');
  });

  it('says how many people received the Lecturer role', () => {
    expect(describeGrantedLecturers(0)).toBe('Không có người nào được cấp thêm vai trò Giảng viên.');
    expect(describeGrantedLecturers(5)).toBe('Đã cấp vai trò Giảng viên cho 5 người.');
    expect(describeGrantedLecturers(1200)).toBe('Đã cấp vai trò Giảng viên cho 1.200 người.');
  });
});
