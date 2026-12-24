import { describe, expect, test } from 'vitest';
import { checkQualification, emptyQualification, qualificationRequest, valuesOf } from './qualification-form';
import type { QualificationValues } from './qualification-form';

const valid: QualificationValues = { kind: 'EDUCATION', title: 'Tiến sĩ', fieldOfStudy: '', issuer: 'Đại học Đà Nẵng', issuedYear: '2015' };
const check = (changes: Partial<QualificationValues>) => checkQualification({ ...valid, ...changes }, 'bằng cấp', 2026);

describe('checkQualification', () => {
  test('accepts a degree without a field of study', () => {
    expect(check({})).toEqual({});
  });

  test('names every field that is missing, in the order of the form', () => {
    expect(Object.entries(checkQualification(emptyQualification('LANGUAGE'), 'chứng chỉ', 2026))).toEqual([
      ['title', 'Hãy nhập chứng chỉ.'],
      ['issuer', 'Hãy nhập nơi cấp.'],
      ['issuedYear', 'Hãy nhập năm cấp.'],
    ]);
  });

  test('counts characters without the spaces around the text', () => {
    expect(check({ title: ' a ' })).toHaveProperty('title');
    expect(check({ title: ` ${'a'.repeat(200)} ` })).toEqual({});
    expect(check({ issuer: 'a'.repeat(201) })).toHaveProperty('issuer');
  });

  test('checks the field of study only for a degree', () => {
    expect(check({ fieldOfStudy: 'a'.repeat(201) })).toHaveProperty('fieldOfStudy');
    expect(check({ kind: 'LANGUAGE', fieldOfStudy: 'a'.repeat(201) })).toEqual({});
  });

  test.each(['1950', '2026', ' 2000 '])('accepts the year %s', issuedYear => expect(check({ issuedYear })).toEqual({}));
  test.each(['1949', '2027', '20', '2e3', 'abcd'])('refuses the year %s', issuedYear => {
    expect(check({ issuedYear })).toEqual({ issuedYear: 'Nhập năm từ 1950 đến 2026.' });
  });
});

describe('qualificationRequest', () => {
  test('trims the text and sends an empty field of study as null', () => {
    expect(qualificationRequest({ ...valid, title: ' Tiến sĩ ', fieldOfStudy: '  ', issuedYear: ' 2015' }))
      .toEqual({ kind: 'EDUCATION', title: 'Tiến sĩ', fieldOfStudy: null, issuer: 'Đại học Đà Nẵng', issuedYear: 2015 });
  });

  test('sends no field of study with a certificate', () => {
    expect(qualificationRequest({ ...valid, kind: 'PEDAGOGY', fieldOfStudy: 'Toán' }).fieldOfStudy).toBeNull();
  });

  test('an entry that is opened and saved without a change stays the same', () => {
    const entry = { id: 'q-1', kind: 'EDUCATION' as const, title: 'Thạc sĩ', fieldOfStudy: null, issuer: 'VKU', issuedYear: 2010 };
    expect({ id: 'q-1', ...qualificationRequest(valuesOf(entry)) }).toEqual(entry);
  });
});
