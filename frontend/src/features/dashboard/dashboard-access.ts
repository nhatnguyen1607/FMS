import type { ActiveRole, Portfolio } from '../../shared/session';

export type CardKey =
  | 'teaching-hours'
  | 'missing-hours'
  | 'indexed-papers'
  | 'warned-students'
  | 'warned-classes'
  | 'pending-approvals'
  | 'my-workload'
  | 'my-requests'
  | 'unassigned-users'
  | 'missing-people'
  | 'broken-rooms'
  | 'school-data-load';

export type AlertKey =
  | 'overloaded'
  | 'high-failure'
  | 'overdue-requests'
  | 'overdue-plans'
  | 'overdue-councils'
  | 'late-theses'
  | 'broken-equipment'
  | 'rooms-with-broken-equipment'
  | 'advised-warned';

export type PendingKey =
  | 'requests'
  | 'plans'
  | 'councils'
  | 'syllabuses'
  | 'outputs'
  | 'student-projects'
  | 'conferences'
  | 'lab-bookings'
  | 'faculty-rules';

export type SyllabusReviewStep = 'HEAD_REVIEW' | 'VICE_DEAN_REVIEW' | 'DEAN_REVIEW';

export type DashboardBlocks = {
  cards: readonly CardKey[];
  chart: boolean;
  alerts: readonly AlertKey[];
  pending: readonly PendingKey[];
  week: boolean;
  graduationNote: boolean;
  syllabusReviewStatus: SyllabusReviewStep | null;
  needsSemesters: boolean;
};

type RoleKey = Exclude<ActiveRole['role'], 'ViceDean'> | `ViceDean:${Portfolio | 'none'}`;

const blockTable: Record<RoleKey, DashboardBlocks> = {
  Dean: {
    cards: ['teaching-hours', 'indexed-papers', 'warned-students', 'pending-approvals'],
    chart: true,
    alerts: ['overloaded', 'high-failure', 'overdue-requests', 'overdue-plans', 'overdue-councils', 'late-theses', 'broken-equipment'],
    pending: ['requests', 'plans', 'councils', 'syllabuses', 'outputs', 'student-projects', 'conferences', 'faculty-rules'],
    week: false,
    graduationNote: true,
    syllabusReviewStatus: 'DEAN_REVIEW',
    needsSemesters: true,
  },
  DepartmentHead: {
    cards: ['missing-hours', 'warned-classes', 'pending-approvals'],
    chart: false,
    alerts: ['high-failure', 'overdue-requests', 'late-theses'],
    pending: ['requests', 'syllabuses'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: 'HEAD_REVIEW',
    needsSemesters: true,
  },
  'ViceDean:training': {
    cards: ['warned-students', 'pending-approvals'],
    chart: false,
    alerts: ['high-failure', 'overdue-requests', 'late-theses'],
    pending: ['requests', 'syllabuses'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: 'VICE_DEAN_REVIEW',
    needsSemesters: false,
  },
  'ViceDean:research': {
    cards: ['indexed-papers', 'pending-approvals'],
    chart: false,
    alerts: ['overdue-requests'],
    pending: ['requests', 'outputs', 'student-projects', 'conferences'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: true,
  },
  'ViceDean:facilities': {
    cards: ['pending-approvals'],
    chart: false,
    alerts: ['overdue-requests', 'broken-equipment'],
    pending: ['requests', 'lab-bookings'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: false,
  },
  'ViceDean:none': {
    cards: ['pending-approvals'],
    chart: false,
    alerts: ['overdue-requests'],
    pending: ['requests'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: false,
  },
  Secretary: {
    cards: ['indexed-papers', 'warned-students'],
    chart: false,
    alerts: ['high-failure', 'overdue-requests', 'late-theses', 'broken-equipment'],
    pending: ['outputs', 'student-projects', 'lab-bookings'],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: true,
  },
  Lecturer: {
    cards: ['my-workload', 'my-requests'],
    chart: false,
    alerts: ['late-theses', 'advised-warned'],
    pending: [],
    week: true,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: true,
  },
  Admin: {
    cards: ['unassigned-users', 'missing-people', 'broken-rooms', 'school-data-load'],
    chart: false,
    alerts: ['rooms-with-broken-equipment'],
    pending: [],
    week: false,
    graduationNote: false,
    syllabusReviewStatus: null,
    needsSemesters: false,
  },
};

export function dashboardBlocksFor({ role, portfolio }: ActiveRole): DashboardBlocks {
  if (role === 'ViceDean') return blockTable[`ViceDean:${portfolio ?? 'none'}`];
  return blockTable[role];
}
