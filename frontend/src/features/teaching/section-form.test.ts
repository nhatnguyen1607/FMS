import { describe, expect, test } from 'vitest';
import { checkSection, emptySection, sectionRequest } from './section-form';

const session = { weekday: '2', firstPeriod: '1', lastPeriod: '3', room: ' A101 ' };
const right = { ...emptySection, courseId: 'c', classCode: ' K1 ', studentCount: '40', sessions: [session] };

describe('checkSection', () => {
  test('accepts a complete class', () => expect(checkSection(right)).toBeNull());

  test.each([
    [{ courseId: '' }, 'Hãy chọn học phần.'],
    [{ classCode: ' ' }, 'Hãy nhập mã lớp.'],
    [{ studentCount: '4a' }, 'Hãy nhập sĩ số bằng số.'],
    [{ sessions: [{ ...session, lastPeriod: '' }] }, 'Buổi 1: hãy nhập tiết bắt đầu và tiết kết thúc.'],
    [{ sessions: [session, { ...session, firstPeriod: '5' }] }, 'Buổi 2: tiết kết thúc phải từ tiết bắt đầu trở đi.'],
    [{ sessions: [{ ...session, room: ' ' }] }, 'Buổi 1: hãy nhập phòng.'],
  ])('refuses %j', (changes, message) => expect(checkSection({ ...right, ...changes })).toBe(message));
});

test('sends numbers and trimmed text', () => {
  expect(sectionRequest(right)).toMatchObject({
    classCode: 'K1', studentCount: 40, sessions: [{ weekday: 2, firstPeriod: 1, lastPeriod: 3, room: 'A101' }],
  });
});
