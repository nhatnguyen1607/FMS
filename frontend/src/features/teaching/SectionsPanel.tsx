import { useState } from 'react';
import { formatNumber } from '../../shared/format-number';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { roleLabels } from '../../shared/roles';
import { StatusBadge } from '../../shared/StatusBadge';
import { weekdayName, weekdays } from '../../shared/timetable';
import { LecturerPicker } from './LecturerPicker';
import { emptySectionFilter, filterSections } from './section-filter';
import type { SectionState } from './section-filter';
import { classTypeLabels, hasWarning, languageLabels, needsReason } from './teaching-api';
import type { PlanDetail, Section, SectionLecturer } from './teaching-api';
import { Hours, SessionList } from './TeachingParts';
import { describeClash, describeHours } from './timetable';

export function SectionsPanel({ detail, busy, onAssign, onReplace, onExplain }: {
  detail: PlanDetail;
  busy: boolean;
  onAssign: (section: Section, lecturer: { id: string; name: string } | null) => void;
  /** Only for a class of an approved plan. */
  onReplace: (section: Section, lecturer: { id: string; name: string }) => void;
  onExplain: (section: Section) => void;
}) {
  const { can, sections, schoolChanges } = detail;
  const [filter, setFilter] = useState(emptySectionFilter);
  const [openId, setOpenId] = useState<string | null>(null);
  const removedCodes = new Set(schoolChanges.filter(({ kind }) => kind === 'REMOVED').map(({ classCode }) => classCode));
  const shown = filterSections(sections, filter);
  const close = () => setOpenId(null);
  const filterActive = filter.search.trim() !== '' || filter.weekday !== '' || filter.state !== '';

  return <>
    {sections.length > 0 && <FilterBar label="Bộ lọc lớp học phần" total={shown.length} noun="lớp" active={filterActive} onClear={() => setFilter(emptySectionFilter)}>
      <SearchFilter label="Tìm lớp" placeholder="Mã lớp, học phần hoặc giảng viên" value={filter.search} onChange={search => setFilter({ ...filter, search })} />
      <label>Ngày học
        <select value={filter.weekday} onChange={event => setFilter({ ...filter, weekday: event.target.value })}>
          <option value="">Tất cả các ngày</option>
          {weekdays.map(weekday => <option value={weekday} key={weekday}>{weekdayName(weekday)}</option>)}
        </select>
      </label>
      <label>Tình trạng
        <select value={filter.state} onChange={event => setFilter({ ...filter, state: event.target.value as SectionState })}>
          <option value="">Tất cả lớp</option>
          <option value="unassigned">Chưa có giảng viên</option>
          <option value="warning">Có cảnh báo</option>
        </select>
      </label>
    </FilterBar>}
    <section className="workspace-panel" aria-label="Lớp học phần" aria-busy={busy}>
      <div className="workspace-panel-header">
        <h2>Lớp học phần <span className="workspace-count">{formatNumber(sections.length)}</span></h2>
      </div>
      {shown.length === 0
        ? <p className="workspace-empty">{sections.length > 0 ? 'Không có lớp nào khớp bộ lọc.'
          : 'Phòng Đào tạo chưa gửi lớp nào của Bộ môn trong học kỳ này.'}</p>
        : <div className="workspace-table-scroll" tabIndex={0} role="region" aria-label="Bảng lớp học phần">
          <table className="workspace-table workspace-stack-table sections-table">
            <thead><tr>
              <th scope="col">Mã lớp</th>
              <th scope="col">Học phần</th>
              <th scope="col">Lịch học</th>
              <th scope="col" className="workspace-num">Sĩ số</th>
              <th scope="col">{roleLabels.Lecturer}</th>
              <th scope="col" className="workspace-num">Giờ quy đổi</th>
              <th scope="col">Cảnh báo</th>
            </tr></thead>
            {shown.map(section => <tbody key={section.id}>
              <tr>
                <th scope="row"><strong>{section.classCode}</strong><ClassKind section={section} /></th>
                <td data-label="Học phần"><div>{section.course.name}<span className="section-course-code">{section.course.code}, {section.course.credits} tín chỉ</span></div></td>
                <td data-label="Lịch học"><SessionList sessions={section.sessions} /></td>
                <td data-label="Sĩ số" className="workspace-num">{formatNumber(section.studentCount)}</td>
                <td data-label={roleLabels.Lecturer}><div className="section-lecturer">
                  <LecturerCell lecturer={section.lecturer} />
                  {(can.assign || (can.replace && !removedCodes.has(section.classCode))) && (removedCodes.has(section.classCode)
                    ? <button className="workspace-button workspace-danger" type="button" disabled={busy}
                      aria-label={`Bỏ gán giảng viên khỏi lớp ${section.classCode}`} onClick={() => onAssign(section, null)}>Bỏ gán</button>
                    : <button className="workspace-button workspace-edit" type="button" disabled={busy}
                      aria-expanded={openId === section.id} aria-label={`${section.lecturer ? 'Đổi' : 'Chọn'} giảng viên cho lớp ${section.classCode}`}
                      onClick={() => setOpenId(openId === section.id ? null : section.id)}>{section.lecturer ? 'Đổi' : 'Chọn giảng viên'}</button>)}
                </div></td>
                <td data-label="Giờ quy đổi" className="workspace-num">{section.lecturer ? <Hours value={section.convertedHours} /> : <span className="workspace-muted">—</span>}</td>
                <td data-label="Cảnh báo"><Warnings section={section} removed={removedCodes.has(section.classCode)} missingReason={needsReason(section, sections)} onExplain={can.assign ? () => onExplain(section) : undefined} busy={busy} /></td>
              </tr>
              {openId === section.id && (can.assign || can.replace) && <tr className="section-open-row"><td colSpan={7}>
                <LecturerPicker section={section} busy={busy} onCancel={close}
                  onPick={lecturer => { (can.assign ? onAssign : onReplace)(section, lecturer); close(); }}
                  onRemove={can.assign ? () => { onAssign(section, null); close(); } : undefined} />
              </td></tr>}
            </tbody>)}
          </table>
        </div>}
    </section>
  </>;
}

/** Only what differs from an ordinary class in Vietnamese. */
function ClassKind({ section: { classType, language } }: { section: Section }) {
  const kinds = [classType !== 'STANDARD' && classTypeLabels[classType], language !== 'VI' && languageLabels[language]].filter(Boolean);
  return kinds.length > 0 && <span className="section-kind">{kinds.join(', ')}</span>;
}

function LecturerCell({ lecturer }: { lecturer: SectionLecturer | null }) {
  if (!lecturer) return <span className="section-unassigned">Chưa gán</span>;
  return <div><strong>{lecturer.name}</strong>
    {lecturer.hoursVisible && <span className="section-course-code">Còn thiếu: {describeHours(lecturer.missingHours)}</span>}
  </div>;
}

function Warnings({ section, removed, missingReason, busy, onExplain }: {
  section: Section; removed: boolean; missingReason: boolean; busy: boolean; onExplain: (() => void) | undefined;
}) {
  if (!removed && !hasWarning(section)) return <span className="workspace-muted">—</span>;
  const { lecturer } = section;
  return <div className="badge-list">
    {removed && <StatusBadge tone="danger">Phòng Đào tạo đã bỏ lớp</StatusBadge>}
    {lecturer?.clash && <>
      <StatusBadge tone="danger">Trùng lịch</StatusBadge>
      <span className="section-reason">{describeClash(lecturer.clash)}</span>
    </>}
    {lecturer?.majorFit === 'MISMATCH' && <StatusBadge tone="warning">Sai chuyên môn</StatusBadge>}
    {lecturer?.overloaded && <>
      <StatusBadge tone="warning">Vượt 150%</StatusBadge>
      {lecturer.overloadReason && <span className="section-reason">{lecturer.overloadReason}</span>}
      {onExplain && (missingReason || lecturer.overloadReason) && <button className="workspace-button workspace-edit" type="button" disabled={busy} onClick={onExplain}>
        {lecturer.overloadReason ? 'Sửa giải trình' : 'Giải trình'}</button>}
    </>}
  </div>;
}
