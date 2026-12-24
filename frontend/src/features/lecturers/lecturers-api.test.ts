import { expect, test } from 'vitest';
import { academicRankLabels, certificateKindLabels, degreeLabels, describeTitles } from './lecturers-api';

test('names every title and certificate type', () => {
  expect(academicRankLabels).toEqual({ GS: 'Giáo sư', PGS: 'Phó Giáo sư' });
  expect(degreeLabels).toEqual({ TSKH: 'Tiến sĩ khoa học', TS: 'Tiến sĩ', THS: 'Thạc sĩ', CN: 'Cử nhân' });
  expect(certificateKindLabels).toEqual({ LANGUAGE: 'Ngoại ngữ', PEDAGOGY: 'Sư phạm' });
});

test('joins the titles that are filled in', () => {
  expect(describeTitles({ academicRank: 'PGS', degree: 'TS' })).toBe('Phó Giáo sư, Tiến sĩ');
  expect(describeTitles({ academicRank: null, degree: 'THS' })).toBe('Thạc sĩ');
  expect(describeTitles({ academicRank: null, degree: null })).toBeNull();
});
