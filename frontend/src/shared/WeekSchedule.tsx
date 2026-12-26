import type { ReactNode } from 'react';
import { describePeriods, weekdayName, weekdays } from './timetable';
import './WeekSchedule.css';

export type WeekScheduleSession = { weekday: number; firstPeriod: number; lastPeriod: number; room: string };
export type WeekScheduleSection = { id: string; classCode: string; course: { name: string }; sessions: readonly WeekScheduleSession[] };

export function WeekSchedule({ title = 'Lịch trong tuần', subtitle, action, sections }: {
  title?: string;
  subtitle?: string;
  action?: ReactNode;
  sections: readonly WeekScheduleSection[];
}) {
  const lessons = sections.flatMap(section => section.sessions.map(session => ({ ...session, section })));
  return <section className="workspace-panel week-panel">
    <div className="workspace-panel-header">
      <div>
        <h2>{title}</h2>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {action}
    </div>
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
