import { expect, test } from 'vitest';
import { describeCouncilObstacle, describeProgress } from './theses-api';
import type { CouncilDetail } from './theses-api';

test('says where a thesis stands', () => {
  expect(describeProgress({ status: 'IN_PROGRESS', step: 1 })).toBe('Đề cương');
  expect(describeProgress({ status: 'FAILED', step: 2 })).toBe('Dừng ở mốc Bản thảo');
  expect(describeProgress({ status: 'FAILED', step: 5 })).toBe('Không đạt sau bảo vệ');
  expect(describeProgress({ status: 'PASSED', step: 5 })).toBe('Đạt sau bảo vệ');
  expect(describeProgress({ status: 'IN_PROGRESS', step: 5 })).toBe('Đã có điểm bảo vệ');
});

test('names what a council still needs before it is sent', () => {
  const thesis = { id: '1', studentCode: 'S1', studentName: 'An', titleVi: 'A', status: 'IN_PROGRESS', supervisorName: 'B', reviewerName: null, hasScores: false } as const;
  const secretary = { id: '2', name: 'C', role: 'SECRETARY' } as const;
  const describe = (members: CouncilDetail['members'], theses: CouncilDetail['theses']) => describeCouncilObstacle({ members, theses });
  expect(describe([secretary], [])).toContain('ít nhất một khóa luận');
  expect(describe([{ ...secretary, role: 'CHAIR' }], [thesis])).toContain('thư ký');
  expect(describe([secretary], [thesis])).toBe('Chưa có giảng viên phản biện: An.');
  expect(describe([secretary], [{ ...thesis, reviewerName: 'D' }])).toBeNull();
});
