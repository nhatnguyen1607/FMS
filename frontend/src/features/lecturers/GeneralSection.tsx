import { useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Fact, missingValue } from '../../shared/ProfileParts';
import type { ProfileChange } from './LecturerProfileScreen';
import { academicRankLabels, degreeLabels } from './lecturers-api';
import type { AcademicRank, Degree, LecturerProfile, Titles } from './lecturers-api';
import { ProfileSection } from './ProfileSection';

export function GeneralSection({ lecturer, busy, onSave }: {
  lecturer: LecturerProfile;
  busy: boolean;
  onSave: (change: ProfileChange) => void;
}) {
  const [editing, setEditing] = useState(false);
  const section = useRef<HTMLElement>(null);

  function close() {
    setEditing(false);
    section.current?.focus();
  }

  function save(titles: Titles) {
    onSave({ path: '/titles', method: 'PUT', body: titles, success: 'Đã cập nhật học hàm, học vị.', onSuccess: close });
  }

  const canOpen = lecturer.canEditTitles && !editing;
  return <ProfileSection ref={section} heading="Thông tin chung" icon="person"
    action={canOpen && <button className="workspace-button workspace-edit" type="button" disabled={busy} onClick={() => setEditing(true)}>Sửa học hàm, học vị</button>}>
    <dl className="profile-facts lecturer-facts">
      <Fact label="Họ và tên" value={lecturer.name} />
      <Fact label="Mã cán bộ" value={lecturer.staffCode} />
      <Fact label="Email" value={lecturer.email} />
      <Fact label="Khoa" value={lecturer.faculties.join('\n')} />
      <Fact label="Bộ môn" value={lecturer.departments.join('\n')} />
      {!editing && <>
        <Fact label="Học hàm" value={lecturer.academicRank && academicRankLabels[lecturer.academicRank]} />
        <Fact label="Học vị" value={lecturer.degree && degreeLabels[lecturer.degree]} />
      </>}
    </dl>
    {editing && <TitlesForm titles={lecturer} busy={busy} onSubmit={save} onCancel={close} />}
  </ProfileSection>;
}

function TitlesForm({ titles, busy, onSubmit, onCancel }: {
  titles: Titles;
  busy: boolean;
  onSubmit: (titles: Titles) => void;
  onCancel: () => void;
}) {
  const [academicRank, setAcademicRank] = useState(titles.academicRank);
  const [degree, setDegree] = useState(titles.degree);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSubmit({ academicRank, degree });
  }

  return <form className="workspace-form lecturer-form" aria-label="Sửa học hàm, học vị" onSubmit={submit}>
    <div className="workspace-form-grid">
      <label>Học hàm
        <select autoFocus value={academicRank ?? ''} onChange={event => setAcademicRank(event.target.value as AcademicRank || null)}>
          <option value="">{missingValue}</option>
          {Object.entries(academicRankLabels).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>
      <label>Học vị
        <select value={degree ?? ''} onChange={event => setDegree(event.target.value as Degree || null)}>
          <option value="">{missingValue}</option>
          {Object.entries(degreeLabels).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select>
      </label>
    </div>
    <div className="workspace-inline">
      <button className="workspace-button workspace-primary" type="submit" disabled={busy}>Lưu thay đổi</button>
      <button className="workspace-button" type="button" disabled={busy} onClick={onCancel}>Hủy</button>
    </div>
  </form>;
}
