import { describe, expect, test } from 'vitest';
import { studyStatuses, studyStatusLabels, studyStatusOrder } from './student-status';

describe('studyStatus', () => {
  test('keeps the exact Vietnamese labels and display order', () => {
    expect(studyStatusOrder).toEqual(['STUDYING', 'EXPELLED', 'GRADUATED']);
    expect(studyStatusLabels).toEqual({
      STUDYING: 'Đang học',
      EXPELLED: 'Bị buộc thôi học',
      GRADUATED: 'Đã tốt nghiệp',
    });
    expect(studyStatuses.STUDYING.tone).toBe('success');
    expect(studyStatuses.EXPELLED.tone).toBe('danger');
    expect(studyStatuses.GRADUATED.tone).toBe('neutral');
  });
});
