import { useState } from 'react';
import { formatNumber, notConfigured } from '../../shared/format-number';
import { SemesterFilter } from '../../shared/SemesterFilter';
import { currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { FilterBar } from '../../shared/ListFilters';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { useServerData } from '../../shared/server-data';
import { StatCards } from '../../shared/StatCards';
import { describePeriods, weekdayName, weekdays } from '../../shared/timetable';
import type { OwnSection, OwnTeaching } from './teaching-api';
import { Hours, PlanStatusBadge } from './TeachingParts';

export function MyTeachingScreen() {
  const semesters = useServerData<Semester[]>('/semesters');
  const [chosenId, setChosenId] = useState('');
  const semesterId = chosenId || currentSemester(semesters.data ?? [], todayText())?.id;
  const own = useServerData<OwnTeaching>(semesterId ? `/my-teaching?semesterId=${semesterId}` : null);

  return <>
    <SourceErrors sources={[semesters, own]} />
    {semesters.data && <FilterBar label="Chọn học kỳ" total={own.data?.sections.length} noun="lớp" active={chosenId !== ''} onClear={() => setChosenId('')}>
      <SemesterFilter semesters={semesters.data} value={semesterId ?? ''} onChange={setChosenId} />
    </FilterBar>}
    {semesters.data?.length === 0 && <section className="workspace-panel"><p className="workspace-empty">Chưa nhận được dữ liệu học kỳ từ Phòng Đào tạo.</p></section>}
    {own.data ? <div className="my-teaching" aria-busy={own.loading}>
      <YearHours own={own.data} />
      {own.data.sections.length === 0
        ? <section className="workspace-panel"><p className="workspace-empty">Bạn chưa được phân công lớp nào trong học kỳ này.</p></section>
        : <>
          <WeekPlan sections={own.data.sections} />
          <OwnSections sections={own.data.sections} />
        </>}
    </div> : (semesters.loading || own.loading) && <LoadingPanel />}
  </>;
}

function YearHours({ own: { quota, yearHours, missingHours } }: { own: OwnTeaching }) {
  const card = (value: number | null) => value === null ? { value: '—', detail: notConfigured } : { value: formatNumber(value), unit: 'giờ', detail: 'Cả năm học' };
  return <StatCards title="Giờ giảng trong năm học" items={[
    { label: 'Định mức', icon: 'card', ...card(quota) },
    { label: 'Đã phân công', icon: 'education', ...card(yearHours) },
    { label: 'Còn thiếu', icon: 'calendar', tone: missingHours === 0 ? 'success' : 'info', ...card(missingHours) },
  ]} />;
}

function WeekPlan({ sections }: { sections: OwnSection[] }) {
  const lessons = sections.flatMap(section => section.sessions.map(session => ({ ...session, section })));
  return <section className="workspace-panel week-panel">
    <div className="workspace-panel-header"><h2>Lịch trong tuần</h2></div>
    <ol className="week">
      {weekdays.map(weekday => {
        const today = lessons.filter(lesson => lesson.weekday === weekday).sort((a, b) => a.firstPeriod - b.firstPeriod);
        return <li key={weekday} className={today.length === 0 ? 'is-free' : undefined}>
          <h3>{weekdayName(weekday)}</h3>
          {today.length === 0 && <p className="workspace-muted">Không có lớp</p>}
          {today.map(({ section, firstPeriod, lastPeriod, room }) => <div className="lesson" key={`${section.id}-${firstPeriod}`}>
            <span className="lesson-time">{describePeriods({ firstPeriod, lastPeriod }).replace('tiết', 'Tiết')}</span>
            <strong>{section.course.name}</strong>
            <span>Lớp {section.classCode}</span>
            <span>Phòng {room}</span>
          </div>)}
        </li>;
      })}
    </ol>
  </section>;
}

function OwnSections({ sections }: { sections: OwnSection[] }) {
  return <section className="workspace-panel">
    <div className="workspace-panel-header"><h2>Lớp được phân công</h2></div>
    <table className="workspace-table workspace-stack-table">
      <thead><tr>
        <th scope="col">Mã lớp</th><th scope="col">Học phần</th><th scope="col">Bộ môn</th><th scope="col" className="workspace-num">Sĩ số</th>
        <th scope="col" className="workspace-num">Giờ quy đổi</th><th scope="col">Bản phân công</th>
      </tr></thead>
      <tbody>{sections.map(section => <tr key={section.id}>
        <th scope="row"><strong>{section.classCode}</strong></th>
        <td data-label="Học phần">{section.course.name}</td>
        <td data-label="Bộ môn">{section.departmentName}</td>
        <td data-label="Sĩ số" className="workspace-num">{formatNumber(section.studentCount)}</td>
        <td data-label="Giờ quy đổi" className="workspace-num"><Hours value={section.convertedHours} /></td>
        <td data-label="Bản phân công"><PlanStatusBadge status={section.planStatus} /></td>
      </tr>)}</tbody>
    </table>
  </section>;
}
