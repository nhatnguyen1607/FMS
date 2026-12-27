import { describe, expect, test } from 'vitest';
import { describeNotification, describeUnreadBell, formatUnreadBadge, unknownNotificationText } from './notification-text';
import { readNotificationsAddress } from './notifications-address';
import { emptyNotificationsQuery, notificationsPath } from './notifications-query';

const allKinds = [
  'faculty_rules.saved',
  'faculty_rules.approved',
  'workload.closed',
  'research.waiting',
  'research.verified',
  'research.approved',
  'research.returned',
  'research.join_requested',
  'research.join_declined',
  'research.author_joined',
  'research.author_left',
  'syllabus.waiting',
  'syllabus.approved',
  'syllabus.returned',
  'teaching_plan.opened',
  'teaching_plan.submitted',
  'teaching_plan.approved',
  'teaching_plan.rejected',
  'teaching_plan.reopened',
  'teaching_plan.assigned',
  'teaching_plan.adjusted',
  'course_section.reassigned',
  'thesis.registered',
  'thesis.supervisor_changed',
  'thesis.reviewer_chosen',
  'thesis.reviewer_changed',
  'thesis.draft_submitted',
  'thesis.plagiarism_too_high',
  'thesis.scored',
  'thesis.graded',
  'thesis.failed',
  'thesis.fail_undone',
  'thesis.cancelled',
  'thesis_council.submitted',
  'thesis_council.approved',
  'thesis_council.rejected',
  'thesis_council.reopened',
  'request.waiting',
  'request.forwarded',
  'request.approved',
  'request.rejected',
  'request.withdrawn',
  'request.edited',
  'request.waiting_edited',
  'request.decided_in_place',
  'request.cancel_requested',
  'request.cancelled',
  'request.cancel_refused',
  'delegation.created',
  'delegation.ended',
  'lab_booking.waiting',
  'lab_booking.approved',
  'lab_booking.rejected',
  'lab_booking.edited',
  'lab_booking.cancelled',
  'equipment_report.created',
  'equipment_report.started',
  'equipment_report.finished',
  'class_adviser.received',
  'class_warnings.received',
  'student_project.waiting',
  'student_project.approved',
  'student_project.returned',
  'student_project.submitted',
  'student_project.finished',
  'student_project.corrected',
  'conference.waiting',
  'conference.approved',
  'conference.returned',
];

describe('notification text', () => {
  test.each(allKinds)('gives a Vietnamese sentence for %s', kind => {
    const sentence = describeNotification(kind);
    expect(sentence.length).toBeGreaterThan(0);
    expect(sentence).not.toBe(unknownNotificationText);
  });

  test('falls back to a general message for an unknown kind', () => {
    expect(describeNotification('something.new')).toBe('Có cập nhật mới');
  });

  test('describes co-author confirmation notifications for declarer and applicant', () => {
    expect(describeNotification('research.join_requested')).toContain('xác nhận');
    expect(describeNotification('research.join_declined')).toContain('từ chối');
    expect(describeNotification('research.author_joined')).toBe('Yêu cầu liên kết vào công trình nghiên cứu của bạn đã được xác nhận.');
  });
});

describe('unread counter', () => {
  test('formats badge text and caps values above 99', () => {
    expect(formatUnreadBadge(0)).toBe('');
    expect(formatUnreadBadge(1)).toBe('1');
    expect(formatUnreadBadge(99)).toBe('99');
    expect(formatUnreadBadge(100)).toBe('99+');
    expect(formatUnreadBadge(250)).toBe('99+');
  });

  test('builds an accessible bell label', () => {
    expect(describeUnreadBell(0)).toBe('Thông báo');
    expect(describeUnreadBell(3)).toBe('Thông báo, 3 chưa đọc');
    expect(describeUnreadBell(120)).toBe('Thông báo, 120 chưa đọc');
  });
});

describe('address and query', () => {
  test('recognizes /notifications and ignores other paths', () => {
    expect(readNotificationsAddress('/notifications')).toEqual({ area: 'notifications' });
    expect(readNotificationsAddress('/notifications/')).toEqual({ area: 'notifications' });
    expect(readNotificationsAddress('/profile')).toBeNull();
  });

  test('builds paged notification paths', () => {
    expect(notificationsPath(emptyNotificationsQuery)).toBe('/notifications?page=1&pageSize=20');
    expect(notificationsPath({ state: 'unread', page: 2 })).toBe('/notifications?state=unread&page=2&pageSize=20');
  });
});
