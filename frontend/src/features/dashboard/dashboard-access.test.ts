import { describe, expect, test } from 'vitest';
import type { ActiveRole } from '../../shared/session';
import { dashboardBlocksFor } from './dashboard-access';

describe('dashboardBlocksFor', () => {
  test('Dean sees full faculty overview, chart, 7 alerts, 8 pending kinds, and graduation note', () => {
    const blocks = dashboardBlocksFor({ role: 'Dean', portfolio: null });
    expect(blocks).toEqual({
      cards: ['teaching-hours', 'indexed-papers', 'warned-students', 'pending-approvals'],
      chart: true,
      alerts: ['overloaded', 'high-failure', 'overdue-requests', 'overdue-plans', 'overdue-councils', 'late-theses', 'broken-equipment'],
      pending: ['requests', 'plans', 'councils', 'syllabuses', 'outputs', 'student-projects', 'conferences', 'faculty-rules'],
      week: false,
      graduationNote: true,
      syllabusReviewStatus: 'DEAN_REVIEW',
      needsSemesters: true,
    });
  });

  test('DepartmentHead sees missing hours, class warnings, department alerts, and own pending steps', () => {
    const blocks = dashboardBlocksFor({ role: 'DepartmentHead', portfolio: null });
    expect(blocks).toEqual({
      cards: ['missing-hours', 'warned-classes', 'pending-approvals'],
      chart: false,
      alerts: ['high-failure', 'overdue-requests', 'late-theses'],
      pending: ['requests', 'syllabuses'],
      week: false,
      graduationNote: false,
      syllabusReviewStatus: 'HEAD_REVIEW',
      needsSemesters: true,
    });
  });

  test.each<[ActiveRole, ReturnType<typeof dashboardBlocksFor>]>([
    [
      { role: 'ViceDean', portfolio: 'training' },
      {
        cards: ['warned-students', 'pending-approvals'],
        chart: false,
        alerts: ['high-failure', 'overdue-requests', 'late-theses'],
        pending: ['requests', 'syllabuses'],
        week: false,
        graduationNote: false,
        syllabusReviewStatus: 'VICE_DEAN_REVIEW',
        needsSemesters: false,
      },
    ],
    [
      { role: 'ViceDean', portfolio: 'research' },
      {
        cards: ['indexed-papers', 'pending-approvals'],
        chart: false,
        alerts: ['overdue-requests'],
        pending: ['requests', 'outputs', 'student-projects', 'conferences'],
        week: false,
        graduationNote: false,
        syllabusReviewStatus: null,
        needsSemesters: true,
      },
    ],
    [
      { role: 'ViceDean', portfolio: 'facilities' },
      {
        cards: ['pending-approvals'],
        chart: false,
        alerts: ['overdue-requests', 'broken-equipment'],
        pending: ['requests', 'lab-bookings'],
        week: false,
        graduationNote: false,
        syllabusReviewStatus: null,
        needsSemesters: false,
      },
    ],
    [
      { role: 'ViceDean', portfolio: null },
      {
        cards: ['pending-approvals'],
        chart: false,
        alerts: ['overdue-requests'],
        pending: ['requests'],
        week: false,
        graduationNote: false,
        syllabusReviewStatus: null,
        needsSemesters: false,
      },
    ],
  ])('ViceDean portfolio %o gets only its permitted blocks', (active, expected) => {
    expect(dashboardBlocksFor(active)).toEqual(expected);
  });

  test('Secretary sees indexed papers, warned students, pending work, and operational alerts', () => {
    expect(dashboardBlocksFor({ role: 'Secretary', portfolio: null })).toEqual({
      cards: ['indexed-papers', 'warned-students'],
      chart: false,
      alerts: ['high-failure', 'overdue-requests', 'late-theses', 'broken-equipment'],
      pending: ['outputs', 'student-projects', 'lab-bookings'],
      week: false,
      graduationNote: false,
      syllabusReviewStatus: null,
      needsSemesters: true,
    });
  });

  test('Lecturer sees own teaching week, own workload, own requests, and own alerts', () => {
    expect(dashboardBlocksFor({ role: 'Lecturer', portfolio: null })).toEqual({
      cards: ['my-workload', 'my-requests'],
      chart: false,
      alerts: ['late-theses', 'advised-warned'],
      pending: [],
      week: true,
      graduationNote: false,
      syllabusReviewStatus: null,
      needsSemesters: true,
    });
  });

  test('Admin IT sees system summary cards and rooms with broken equipment', () => {
    const blocks = dashboardBlocksFor({ role: 'Admin', portfolio: null });
    expect(blocks).toEqual({
      cards: ['unassigned-users', 'missing-people', 'broken-rooms', 'school-data-load'],
      chart: false,
      alerts: ['rooms-with-broken-equipment'],
      pending: [],
      week: false,
      graduationNote: false,
      syllabusReviewStatus: null,
      needsSemesters: false,
    });
  });
});
