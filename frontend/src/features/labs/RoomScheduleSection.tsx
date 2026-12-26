import { useState } from 'react';
import { LoadingPanel, SourceErrors } from '../../shared/ScreenMessages';
import { formatDay, todayText } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import { describePeriods, mondayOf, shiftDay, weekDays, weekdayName, weekdayOf } from '../../shared/timetable';
import type { RoomSchedule } from './labs-api';
import { ScheduleKindBadge } from './LabsParts';

export function RoomScheduleSection({ roomId }: { roomId: string }) {
  const thisMonday = mondayOf(todayText());
  const [weekStart, setWeekStart] = useState(thisMonday);
  const schedule = useServerData<RoomSchedule>(`/labs/rooms/${roomId}/schedule?from=${weekStart}`);
  const shown = schedule.data?.from === weekStart ? schedule.data : null;
  const days = weekDays(weekStart);
  const weekEnd = days[days.length - 1];

  return <section className="workspace-panel lab-schedule-panel" aria-label="Lịch sử dụng phòng trong tuần" aria-busy={schedule.loading}>
    <div className="workspace-panel-header lab-schedule-head">
      <div>
        <h2>Lịch sử dụng trong tuần</h2>
        <p className="workspace-tabular">{formatDay(weekStart)} – {formatDay(weekEnd)}</p>
      </div>
      <div className="workspace-inline">
        <button className="workspace-button" type="button" onClick={() => setWeekStart(day => shiftDay(day, -7))}>Tuần trước</button>
        <button className="workspace-button" type="button" disabled={weekStart === thisMonday} onClick={() => setWeekStart(thisMonday)}>Tuần này</button>
        <button className="workspace-button" type="button" onClick={() => setWeekStart(day => shiftDay(day, 7))}>Tuần sau</button>
      </div>
    </div>
    <SourceErrors sources={[schedule]} />
    {!shown && schedule.error === '' && <LoadingPanel />}
    {shown && <ol className="lab-week">
      {days.map(day => {
        const entries = shown.entries
          .filter(entry => entry.day === day)
          .sort((a, b) => a.firstPeriod - b.firstPeriod || a.lastPeriod - b.lastPeriod);
        return <li key={day} className={entries.length === 0 ? 'is-free' : undefined}>
          <h3>
            <span>{weekdayName(weekdayOf(day))}</span>
            <span className="lab-week-date workspace-tabular">{formatDay(day)}</span>
          </h3>
          {entries.length === 0 && <p className="workspace-muted">Trống</p>}
          {entries.map((entry, index) => (
            <div className={`lab-entry kind-${entry.kind.toLowerCase()}`} key={`${day}-${entry.firstPeriod}-${entry.kind}-${index}`}>
              <div className="lab-entry-head">
                <span className="lab-entry-time workspace-tabular">{describePeriods(entry).replace('tiết', 'Tiết')}</span>
                <ScheduleKindBadge kind={entry.kind} />
              </div>
              {entry.title && <span className="lab-entry-title">{entry.title}</span>}
            </div>
          ))}
        </li>;
      })}
    </ol>}
  </section>;
}
