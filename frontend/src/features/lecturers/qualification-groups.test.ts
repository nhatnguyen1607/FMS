import { expect, test } from 'vitest';
import { describeDetail, groupOf } from './qualification-groups';

test('degrees and certificates belong to different sections', () => {
  expect(groupOf('EDUCATION')).toBe('education');
  expect(groupOf('LANGUAGE')).toBe('certificates');
  expect(groupOf('PEDAGOGY')).toBe('certificates');
});

test('shows the field of study of a degree and the type of a certificate', () => {
  expect(describeDetail({ kind: 'EDUCATION', fieldOfStudy: 'Khoa học máy tính' })).toBe('Khoa học máy tính');
  expect(describeDetail({ kind: 'EDUCATION', fieldOfStudy: null })).toBeNull();
  expect(describeDetail({ kind: 'PEDAGOGY', fieldOfStudy: null })).toBe('Sư phạm');
});
