import { useState } from 'react';
import { nameWithCode } from '../../shared/names';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { StatusBadge } from '../../shared/StatusBadge';
import { majorFits } from './teaching-api';
import type { Candidate, Section } from './teaching-api';
import { describeClash, describeHours } from './timetable';

export function LecturerPicker({ section, busy, onPick, onRemove, onCancel }: {
  section: Section;
  busy: boolean;
  onPick: (lecturer: { id: string; name: string }) => void;
  onRemove: (() => void) | undefined;
  onCancel: () => void;
}) {
  const candidates = useServerData<Candidate[]>(`/course-sections/${section.id}/candidates`);
  const [search, setSearch] = useState('');
  const text = search.trim().toLocaleLowerCase('vi-VN');
  const shown = candidates.data?.filter(({ name }) => name.toLocaleLowerCase('vi-VN').includes(text)) ?? [];

  return <div className="lecturer-picker workspace-form">
    <h2>Chọn giảng viên cho lớp {nameWithCode(section.course.name, section.classCode)}</h2>
    <SourceErrors sources={[candidates]} />
    {candidates.loading && !candidates.data && <LoadingPanel />}
    {candidates.data && <>
      <label>Tìm theo tên
        <input type="search" value={search} autoFocus onChange={event => setSearch(event.target.value)} />
      </label>
      {shown.length === 0 && <p className="workspace-empty">Không tìm thấy giảng viên phù hợp trong Khoa.</p>}
      <ul className="candidate-list">
        {shown.map(candidate => <li key={candidate.id}>
          <button type="button" className="candidate" disabled={busy || candidate.clash !== null || candidate.id === section.lecturer?.id} onClick={() => onPick(candidate)}>
            <span className="candidate-name"><strong>{candidate.name}</strong>
              <span>{candidate.id === section.lecturer?.id ? 'Đang dạy lớp này' : candidate.inDepartment ? 'Trong Bộ môn' : 'Bộ môn khác'}</span></span>
            <StatusBadge tone={majorFits[candidate.majorFit].tone}>{majorFits[candidate.majorFit].label}</StatusBadge>
            {candidate.clash
              ? <span className="candidate-clash"><StatusBadge tone="danger">Trùng lịch</StatusBadge>
                <span>{describeClash(candidate.clash)}</span></span>
              : candidate.hoursVisible && <span className="candidate-hours">Còn thiếu: <strong>{describeHours(candidate.missingHours)}</strong></span>}
          </button>
        </li>)}
      </ul>
    </>}
    <div className="workspace-inline">
      <button className="workspace-button" type="button" onClick={onCancel}>Đóng</button>
      {section.lecturer && onRemove && <button className="workspace-button workspace-danger" type="button" disabled={busy} onClick={onRemove}>Bỏ gán {section.lecturer.name}</button>}
    </div>
  </div>;
}
