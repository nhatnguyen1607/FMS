import type { ReactNode } from 'react';
import { AppLink } from '../../shared/AppLink';
import { semesterName } from '../../shared/semesters';
import { WeekSchedule } from '../../shared/WeekSchedule';
import { BlockErrors, findFailed } from './block-state';
import { myTeachingHref } from './dashboard-sources';
import { noSemestersText } from './dashboard-words';
import type { DashboardData } from './use-dashboard-data';

const title = 'Lịch dạy tuần này';

export function LecturerWeekBlock({ data, onOpen }: { data: DashboardData; onOpen: (href: string) => void }) {
  const { semesters, currentTerm, myTeaching } = data;
  const href = myTeachingHref();
  const openAll = <AppLink className="workspace-button" href={href} onFollow={() => onOpen(href)}>Xem lịch dạy</AppLink>;
  const failed = findFailed([semesters, myTeaching]);
  const sections = myTeaching.data?.sections ?? [];

  if (sections.length > 0) return <div className="dashboard-block dashboard-week">
    <WeekSchedule title={title} subtitle={currentTerm && semesterName(currentTerm.code)} action={openAll} sections={sections} />
  </div>;

  let content: ReactNode = <p className="workspace-loading" role="status">Đang tải dữ liệu…</p>;
  if (failed.length > 0) content = <BlockErrors failed={failed} />;
  else if (semesters.data?.length === 0) content = <p className="workspace-empty">{noSemestersText}</p>;
  else if (myTeaching.data) content = <p className="workspace-empty">Bạn chưa được phân công lớp nào trong học kỳ này.</p>;
  return <section className="workspace-panel dashboard-block dashboard-week" aria-label={title}>
    <div className="workspace-panel-header"><h2>{title}</h2>{openAll}</div>
    {content}
  </section>;
}
