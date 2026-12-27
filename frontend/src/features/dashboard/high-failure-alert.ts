import { formatNumber } from '../../shared/format-number';
import { nameWithCode } from '../../shared/names';
import { semesterName } from '../../shared/semesters';
import { highFailureCourseHref, highFailureListHref } from './dashboard-sources';
import type { DashboardHighFailureAlerts } from './dashboard-sources';

export type HighFailureCourseLink = {
  key: string;
  label: string;
  semesterLabel: string;
  href: string;
};

export type HighFailureAlertView = {
  total: number;
  allHref: string;
  courses: HighFailureCourseLink[];
  remainingText: string;
  /** The list shows one semester, so the person is told when the total covers more. */
  semesterHint: string;
};

export function highFailureAlertView(data: DashboardHighFailureAlerts | null): HighFailureAlertView | null {
  if (!data || data.total <= 0) return null;
  const shown = data.items.slice(0, 2);
  const allHref = highFailureListHref(shown[0]?.semester.id);
  const courses: HighFailureCourseLink[] = shown.map(course => ({
    key: `${course.id}:${course.semester.id}`,
    label: nameWithCode(course.name, course.code),
    semesterLabel: semesterName(course.semester.code),
    href: highFailureCourseHref(course.id, course.semester.id),
  }));
  const remaining = data.total - shown.length;
  const remainingText = shown.length > 0 && remaining > 0 ? `và ${formatNumber(remaining)} mục khác` : '';
  const semesterHint = data.semesters > 1 && courses.length > 0
    ? `Danh sách mở ở ${courses[0].semesterLabel}. Chọn học kỳ khác để xem phần còn lại.` : '';
  return { total: data.total, allHref, courses, remainingText, semesterHint };
}
