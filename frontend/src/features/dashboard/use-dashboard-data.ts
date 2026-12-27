import type { Page } from '../../shared/list-query';
import { currentSemester, todayText } from '../../shared/semesters';
import type { Semester } from '../../shared/semesters';
import { useServerData } from '../../shared/server-data';
import type { ServerData } from '../../shared/server-data';
import type { Assignment } from '../../shared/session';
import { dashboardBlocksFor } from './dashboard-access';
import { alertSpecs, pendingSpecs } from './dashboard-sources';
import type {
  DashboardBookingItem,
  DashboardClassesPage,
  DashboardConferenceItem,
  DashboardCouncilItem,
  DashboardHighFailureAlerts,
  DashboardOutputItem,
  DashboardOwnTeaching,
  DashboardOwnWorkload,
  DashboardPlanItem,
  DashboardProjectItem,
  DashboardReportItem,
  DashboardRequestItem,
  DashboardRoomItem,
  DashboardRuleSheet,
  DashboardSchoolDataPage,
  DashboardStudentsPage,
  DashboardSyllabusItem,
  DashboardThesisItem,
  DashboardWorkloadPage,
  SourceContext,
} from './dashboard-sources';

export function useDashboardData(active: Assignment) {
  const blocks = dashboardBlocksFor(active);
  const semesters = useServerData<Semester[]>(blocks.needsSemesters ? '/semesters' : null);
  const currentTerm = currentSemester(semesters.data ?? [], todayText());
  const year = currentTerm ? String(currentTerm.academicYear) : '';
  const semesterId = currentTerm?.id ?? '';

  const ctx: SourceContext = {
    active,
    year,
  };

  const hasCard = (key: (typeof blocks.cards)[number]) => blocks.cards.includes(key);
  const hasAlert = (key: (typeof blocks.alerts)[number]) => blocks.alerts.includes(key);
  const hasPending = (key: (typeof blocks.pending)[number]) => blocks.pending.includes(key);

  const needsWorkloads = hasCard('teaching-hours') || hasCard('missing-hours') || blocks.chart || hasAlert('overloaded');
  const workloadsPath = needsWorkloads && year
    ? (active.role === 'Dean'
      ? alertSpecs.overloaded.requestPath(ctx)
      : `/workloads?academicYear=${encodeURIComponent(year)}&pageSize=1`)
    : null;
  const workloads = useServerData<DashboardWorkloadPage>(workloadsPath);

  const needsRules = hasCard('indexed-papers') || hasPending('faculty-rules');
  const facultyRules = useServerData<DashboardRuleSheet>(
    needsRules && year ? pendingSpecs['faculty-rules'].requestPath(ctx) : null,
  );

  const indexedPapers = useServerData<Page<DashboardOutputItem>>(
    hasCard('indexed-papers') && year
      ? `/research-outputs?category=INDEXED&status=APPROVED&academicYear=${encodeURIComponent(year)}&pageSize=1`
      : null,
  );

  const needsWarnedStudents = hasCard('warned-students') || hasAlert('advised-warned');
  const warnedStudentsPath = needsWarnedStudents
    ? alertSpecs['advised-warned'].requestPath(ctx)
    : null;
  const warnedStudents = useServerData<DashboardStudentsPage>(warnedStudentsPath);

  const warnedClasses = useServerData<DashboardClassesPage>(
    hasCard('warned-classes') ? '/advising/classes?warned=true&pageSize=1' : null,
  );

  const myWorkload = useServerData<DashboardOwnWorkload>(
    hasCard('my-workload') && year ? `/my-workload?academicYear=${encodeURIComponent(year)}` : null,
  );

  const myRequests = useServerData<Page<DashboardRequestItem>>(
    hasCard('my-requests') ? '/requests?mine=true&status=PENDING&pageSize=1' : null,
  );

  const myTeaching = useServerData<DashboardOwnTeaching>(
    blocks.week && semesterId ? `/my-teaching?semesterId=${encodeURIComponent(semesterId)}` : null,
  );

  const highFailure = useServerData<DashboardHighFailureAlerts>(
    hasAlert('high-failure') ? alertSpecs['high-failure'].requestPath(ctx) : null,
  );
  const overdueRequests = useServerData<Page<DashboardRequestItem>>(
    hasAlert('overdue-requests') ? alertSpecs['overdue-requests'].requestPath(ctx) : null,
  );
  const overduePlans = useServerData<Page<DashboardPlanItem>>(
    hasAlert('overdue-plans') ? alertSpecs['overdue-plans'].requestPath(ctx) : null,
  );
  const overdueCouncils = useServerData<Page<DashboardCouncilItem>>(
    hasAlert('overdue-councils') ? alertSpecs['overdue-councils'].requestPath(ctx) : null,
  );
  const lateTheses = useServerData<Page<DashboardThesisItem>>(
    hasAlert('late-theses') ? alertSpecs['late-theses'].requestPath(ctx) : null,
  );
  const brokenEquipment = useServerData<Page<DashboardReportItem>>(
    hasAlert('broken-equipment') ? alertSpecs['broken-equipment'].requestPath(ctx) : null,
  );
  const brokenRooms = useServerData<Page<DashboardRoomItem>>(
    hasCard('broken-rooms') || hasAlert('rooms-with-broken-equipment')
      ? alertSpecs['rooms-with-broken-equipment'].requestPath(ctx)
      : null,
  );
  const unassignedUsers = useServerData<Page<{ id: string }>>(
    hasCard('unassigned-users') ? '/users?role=unassigned&pageSize=1' : null,
  );
  const schoolData = useServerData<DashboardSchoolDataPage>(
    hasCard('missing-people') || hasCard('school-data-load') ? '/school-data' : null,
  );

  const pendingRequests = useServerData<Page<DashboardRequestItem>>(
    hasPending('requests') ? pendingSpecs.requests.requestPath(ctx) : null,
  );
  const pendingPlans = useServerData<Page<DashboardPlanItem>>(
    hasPending('plans') ? pendingSpecs.plans.requestPath(ctx) : null,
  );
  const pendingCouncils = useServerData<Page<DashboardCouncilItem>>(
    hasPending('councils') ? pendingSpecs.councils.requestPath(ctx) : null,
  );
  const pendingSyllabuses = useServerData<Page<DashboardSyllabusItem>>(
    hasPending('syllabuses') ? pendingSpecs.syllabuses.requestPath(ctx) : null,
  );
  const pendingOutputs = useServerData<Page<DashboardOutputItem>>(
    hasPending('outputs') ? pendingSpecs.outputs.requestPath(ctx) : null,
  );
  const pendingProjects = useServerData<Page<DashboardProjectItem>>(
    hasPending('student-projects') ? pendingSpecs['student-projects'].requestPath(ctx) : null,
  );
  const pendingConferences = useServerData<Page<DashboardConferenceItem>>(
    hasPending('conferences') ? pendingSpecs.conferences.requestPath(ctx) : null,
  );
  const pendingBookings = useServerData<Page<DashboardBookingItem>>(
    hasPending('lab-bookings') ? pendingSpecs['lab-bookings'].requestPath(ctx) : null,
  );

  /** What a block waits for. Some lists can only be asked for once the academic year is known. */
  function sourcesOf(sources: ServerData<unknown>[], needsYear: boolean): ServerData<unknown>[] {
    return needsYear ? [semesters, ...sources] : sources;
  }

  function reloadRequests() {
    if (hasPending('requests')) pendingRequests.reload();
    if (hasAlert('overdue-requests')) overdueRequests.reload();
  }

  return {
    blocks,
    ctx,
    currentTerm,
    year,
    semesters,
    workloads,
    facultyRules,
    indexedPapers,
    warnedStudents,
    warnedClasses,
    myWorkload,
    myRequests,
    myTeaching,
    unassignedUsers,
    schoolData,
    brokenRooms,
    alerts: {
      overloaded: workloads,
      'high-failure': highFailure,
      'overdue-requests': overdueRequests,
      'overdue-plans': overduePlans,
      'overdue-councils': overdueCouncils,
      'late-theses': lateTheses,
      'broken-equipment': brokenEquipment,
      'rooms-with-broken-equipment': brokenRooms,
      'advised-warned': warnedStudents,
    },
    pending: {
      requests: pendingRequests,
      plans: pendingPlans,
      councils: pendingCouncils,
      syllabuses: pendingSyllabuses,
      outputs: pendingOutputs,
      'student-projects': pendingProjects,
      conferences: pendingConferences,
      'lab-bookings': pendingBookings,
      'faculty-rules': facultyRules,
    },
    sourcesOf,
    reloadRequests,
  };
}

export type DashboardData = ReturnType<typeof useDashboardData>;
