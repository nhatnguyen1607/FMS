import { Fact } from '../../shared/ProfileParts';
import { academicRankLabels, degreeLabels } from './lecturers-api';
import type { LecturerProfile } from './lecturers-api';
import { ProfileSection } from './ProfileSection';

/** Comes from the school, so nothing here can be edited. */
export function GeneralSection({ lecturer }: { lecturer: LecturerProfile }) {
  return <ProfileSection heading="Thông tin chung" icon="person">
    <dl className="profile-facts lecturer-facts">
      <Fact label="Họ và tên" value={lecturer.name} />
      <Fact label="Mã cán bộ" value={lecturer.staffCode} />
      <Fact label="Email" value={lecturer.email} />
      <Fact label="Khoa" value={lecturer.faculties.join('\n')} />
      <Fact label="Bộ môn" value={lecturer.departments.join('\n')} />
      <Fact label="Học hàm" value={lecturer.academicRank && academicRankLabels[lecturer.academicRank]} />
      <Fact label="Học vị" value={lecturer.degree && degreeLabels[lecturer.degree]} />
    </dl>
  </ProfileSection>;
}
