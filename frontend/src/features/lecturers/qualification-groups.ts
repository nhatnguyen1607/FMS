import type { IconName } from '../../shared/Icons';
import { certificateKindLabels } from './lecturers-api';
import type { Qualification, QualificationKind } from './lecturers-api';

export type QualificationGroup = 'education' | 'certificates';

type GroupDescription = {
  heading: string;
  icon: IconName;
  /** What one entry is called inside a sentence. */
  noun: string;
  titleLabel: string;
  detailLabel: string;
  newKind: QualificationKind;
  empty: string;
};

export const qualificationGroups: Record<QualificationGroup, GroupDescription> = {
  education: {
    heading: 'Quá trình đào tạo',
    icon: 'education',
    noun: 'bằng cấp',
    titleLabel: 'Bằng cấp',
    detailLabel: 'Ngành',
    newKind: 'EDUCATION',
    empty: 'Chưa cập nhật bằng cấp nào.',
  },
  certificates: {
    heading: 'Chứng chỉ',
    icon: 'certificate',
    noun: 'chứng chỉ',
    titleLabel: 'Chứng chỉ',
    detailLabel: 'Loại',
    newKind: 'LANGUAGE',
    empty: 'Chưa cập nhật chứng chỉ nào.',
  },
};

export function groupOf(kind: QualificationKind): QualificationGroup {
  return kind === 'EDUCATION' ? 'education' : 'certificates';
}

/** The field of study of a degree, or the type of a certificate. */
export function describeDetail({ kind, fieldOfStudy }: Pick<Qualification, 'kind' | 'fieldOfStudy'>): string | null {
  return kind === 'EDUCATION' ? fieldOfStudy : certificateKindLabels[kind];
}
