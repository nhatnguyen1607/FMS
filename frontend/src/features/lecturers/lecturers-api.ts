import type { Page } from '../../shared/list-query';
import { roleLabels } from '../../shared/roles';
import type { Role } from '../../shared/roles';

/** The people of this feature inside a sentence, for example after a count. */
export const lecturersNoun = roleLabels.Lecturer.toLocaleLowerCase('vi-VN');

export const academicRankLabels = {
  GS: 'Giáo sư',
  PGS: 'Phó Giáo sư',
} as const;

export const degreeLabels = {
  TSKH: 'Tiến sĩ khoa học',
  TS: 'Tiến sĩ',
  THS: 'Thạc sĩ',
  CN: 'Cử nhân',
} as const;

export const certificateKindLabels = {
  LANGUAGE: 'Ngoại ngữ',
  PEDAGOGY: 'Sư phạm',
} as const;

export type AcademicRank = keyof typeof academicRankLabels;
export type Degree = keyof typeof degreeLabels;
export type CertificateKind = keyof typeof certificateKindLabels;
export type QualificationKind = 'EDUCATION' | CertificateKind;

export type Titles = { academicRank: AcademicRank | null; degree: Degree | null };

export type Lecturer = Titles & {
  id: string;
  name: string;
  email: string | null;
  staffCode: string | null;
  faculties: string[];
  departments: string[];
  roles: Role[];
};

export type Qualification = {
  id: string;
  kind: QualificationKind;
  title: string;
  fieldOfStudy: string | null;
  issuer: string;
  issuedYear: number;
};

export type LecturerProfile = Lecturer & {
  researchInterests: string | null;
  qualifications: Qualification[];
  canEdit: boolean;
  canEditTitles: boolean;
};

export type LecturerPage = Page<Lecturer>;
export type FacultyChoice = { id: string; name: string };
export type DepartmentChoice = { id: string; name: string; facultyId: string; facultyName: string };

/** The titles in words, for example "Phó Giáo sư, Tiến sĩ". Null when neither is filled in. */
export function describeTitles({ academicRank, degree }: Titles): string | null {
  const titles = [academicRank && academicRankLabels[academicRank], degree && degreeLabels[degree]];
  return titles.filter(Boolean).join(', ') || null;
}
