import { useState } from 'react';
import { formatNumber } from '../../shared/format-number';
import { FilterBar, SearchFilter } from '../../shared/ListFilters';
import { roleLabels } from '../../shared/roles';
import { StatusBadge } from '../../shared/StatusBadge';
import { LecturerPicker } from './LecturerPicker';
import type { SectionChange } from './PlanScreen';
import { SectionForm } from './SectionForm';
import { sectionRequest, valuesOf } from './section-form';
import { emptySectionFilter, filterSections } from './section-filter';
import type { SectionState } from './section-filter';
import { classTypeLabels, languageLabels, needsReason } from './teaching-api';
import type { PlanDetail, Section, SectionLecturer } from './teaching-api';
import { Hours, SessionList } from './TeachingParts';
import { describeHours, weekdayName, weekdays } from './timetable';

type OpenRow = { id: string; form: 'edit' | 'assign' };

export function SectionsPanel({ detail, busy, onAdd, onChange, onAssign, onExplain }: {
  detail: PlanDetail;
  busy: boolean;
  onAdd: (() => void) | undefined;
  onChange: (change: SectionChange) => void;
  onAssign: (section: Section, lecturer: { id: string; name: string } | null) => void;
  onExplain: (section: Section) => void;
}) {
  const { can, plan, sections } = detail;
  const [filter, setFilter] = useState(emptySectionFilter);
  const [open, setOpen] = useState<OpenRow | null>(null);
  const shown = filterSections(sections, filter);
  const close = () => setOpen(null);
  const filterActive = filter.search.trim() !== '' || filter.weekday !== '' || filter.state !== '';

  function remove(section: Section) {
    if (!window.confirm(`Xóa lớp ${section.classCode} cùng lịch học${section.lecturer ? ` và phân công của ${section.lecturer.name}` : ''}?`)) return;
    onChange({ method: 'DELETE', path: `/course-sections/${section.id}`, success: `Đã xóa lớp ${section.classCode}.` });
  }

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
        {can.editSections && onAdd && <button className="workspace-button workspace-edit" type="button" disabled={busy} onClick={onAdd}>Thêm lớp</button>}
      </div>
      {shown.length === 0
        ? <p className="workspace-empty">{sections.length > 0 ? 'Không có lớp nào khớp bộ lọc.'
          : can.editSections ? 'Chưa có lớp nào. Chọn Thêm lớp để nhập lớp đầu tiên cùng lịch học.' : 'Chưa có lớp nào. Giáo vụ Khoa nhập lớp và lịch học.'}</p>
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
              {can.editSections && <th scope="col">Thao tác</th>}
            </tr></thead>
            {shown.map(section => <tbody key={section.id}>
              <tr>
                <th scope="row"><strong>{section.classCode}</strong><ClassKind section={section} /></th>
                <td data-label="Học phần"><div>{section.course.name}<span className="section-course-code">{section.course.code}, {section.course.credits} tín chỉ</span></div></td>
                <td data-label="Lịch học"><SessionList sessions={section.sessions} /></td>
                <td data-label="Sĩ số" className="workspace-num">{formatNumber(section.studentCount)}</td>
                <td data-label={roleLabels.Lecturer}><div className="section-lecturer">
                  <LecturerCell lecturer={section.lecturer} />
                  {can.assign && <button className="workspace-button workspace-edit" type="button" disabled={busy}
                    aria-expanded={open?.id === section.id} aria-label={`${section.lecturer ? 'Đổi' : 'Chọn'} giảng viên cho lớp ${section.classCode}`}
                    onClick={() => setOpen(open?.id === section.id ? null : { id: section.id, form: 'assign' })}>{section.lecturer ? 'Đổi' : 'Chọn giảng viên'}</button>}
                </div></td>
                <td data-label="Giờ quy đổi" className="workspace-num">{section.lecturer ? <Hours value={section.convertedHours} /> : <span className="workspace-muted">—</span>}</td>
                <td data-label="Cảnh báo"><Warnings section={section} missingReason={needsReason(section, sections)} onExplain={can.assign ? () => onExplain(section) : undefined} busy={busy} /></td>
                {can.editSections && <td><div className="workspace-inline section-actions">
                  <button className="workspace-button workspace-edit" type="button" disabled={busy} aria-label={`Sửa lớp ${section.classCode}`}
                    onClick={() => setOpen({ id: section.id, form: 'edit' })}>Sửa</button>
                  <button className="workspace-button workspace-danger" type="button" disabled={busy} aria-label={`Xóa lớp ${section.classCode}`}
                    onClick={() => remove(section)}>Xóa</button>
                </div></td>}
              </tr>
              {open?.id === section.id && <tr className="section-open-row"><td colSpan={can.editSections ? 8 : 7}>
                {open.form === 'edit' && can.editSections && <SectionForm departmentId={plan.departmentId} initialValues={valuesOf(section)} initialCourse={section.course}
                  submitLabel="Lưu thay đổi" busy={busy} onCancel={close} onSubmit={values => onChange({
                    method: 'PUT', path: `/course-sections/${section.id}`, body: sectionRequest(values), success: `Đã cập nhật lớp ${values.classCode.trim()}.`, onSuccess: close,
                  })} />}
                {open.form === 'assign' && can.assign && <LecturerPicker section={section} busy={busy} onCancel={close}
                  onPick={lecturer => { onAssign(section, lecturer); close(); }} />}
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

function Warnings({ section: { lecturer }, missingReason, busy, onExplain }: {
  section: Section; missingReason: boolean; busy: boolean; onExplain: (() => void) | undefined;
}) {
  if (!lecturer || (!lecturer.overloaded && lecturer.majorFit !== 'MISMATCH')) return <span className="workspace-muted">—</span>;
  return <div className="section-warnings">
    {lecturer.majorFit === 'MISMATCH' && <StatusBadge tone="warning">Sai chuyên môn</StatusBadge>}
    {lecturer.overloaded && <>
      <StatusBadge tone="warning">Vượt 150%</StatusBadge>
      {lecturer.overloadReason && <span className="section-reason">{lecturer.overloadReason}</span>}
      {onExplain && (missingReason || lecturer.overloadReason) && <button className="workspace-button workspace-edit" type="button" disabled={busy} onClick={onExplain}>
        {lecturer.overloadReason ? 'Sửa giải trình' : 'Giải trình'}</button>}
    </>}
  </div>;
}
