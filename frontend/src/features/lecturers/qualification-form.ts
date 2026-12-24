import type { Qualification, QualificationKind } from './lecturers-api';

export type QualificationValues = {
  kind: QualificationKind;
  title: string;
  fieldOfStudy: string;
  issuer: string;
  issuedYear: string;
};
export type QualificationField = Exclude<keyof QualificationValues, 'kind'>;
export type QualificationErrors = Partial<Record<QualificationField, string>>;

export const textMaxLength = 200;
export const researchMaxLength = 2000;
const textMinLength = 2;
const firstYear = 1950;

export function valuesOf(qualification: Qualification): QualificationValues {
  return { ...qualification, fieldOfStudy: qualification.fieldOfStudy ?? '', issuedYear: String(qualification.issuedYear) };
}

export function emptyQualification(kind: QualificationKind): QualificationValues {
  return { kind, title: '', fieldOfStudy: '', issuer: '', issuedYear: '' };
}

function checkText(text: string, label: string): string | undefined {
  const { length } = text.trim();
  if (length === 0) return `Hãy nhập ${label}.`;
  if (length < textMinLength || length > textMaxLength) return `Nhập từ ${textMinLength} đến ${textMaxLength} ký tự.`;
}

function checkYear(text: string, currentYear: number): string | undefined {
  const year = text.trim();
  if (year === '') return 'Hãy nhập năm cấp.';
  if (!/^\d{4}$/.test(year) || Number(year) < firstYear || Number(year) > currentYear) return `Nhập năm từ ${firstYear} đến ${currentYear}.`;
}

/** The message for each field that cannot be saved. Empty when everything is right. */
export function checkQualification(values: QualificationValues, titleLabel: string, currentYear: number): QualificationErrors {
  const checks: QualificationErrors = {
    title: checkText(values.title, titleLabel),
    fieldOfStudy: values.kind === 'EDUCATION' && values.fieldOfStudy.trim().length > textMaxLength ? `Nhập tối đa ${textMaxLength} ký tự.` : undefined,
    issuer: checkText(values.issuer, 'nơi cấp'),
    issuedYear: checkYear(values.issuedYear, currentYear),
  };
  return Object.fromEntries(Object.entries(checks).filter(([, message]) => message));
}

export function qualificationRequest({ kind, title, fieldOfStudy, issuer, issuedYear }: QualificationValues) {
  return {
    kind,
    title: title.trim(),
    fieldOfStudy: kind === 'EDUCATION' ? fieldOfStudy.trim() || null : null,
    issuer: issuer.trim(),
    issuedYear: Number(issuedYear),
  };
}
