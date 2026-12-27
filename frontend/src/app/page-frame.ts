import { roleLabels } from '../shared/roles';
import type { Session } from '../shared/session';
import type { View } from './navigation';

const adminTabLabels = {
  faculties: 'Khoa',
  departments: 'Bộ môn',
  'school-data': 'Dữ liệu các phòng',
  people: 'Người dùng và quyền',
} as const;

export function describeView(view: View, session: Pick<Session, 'id'>): string {
  if (view.area === 'dashboard') return 'Tổng quan';
  if (view.area === 'administration') return 'Quản trị';
  if (view.area === 'account') return 'Thông tin tài khoản';
  if (view.area === 'notifications') return 'Thông báo';
  if (view.area === 'history') return 'Lịch sử thao tác';
  if (view.area === 'plans') return 'Phân công giảng dạy';
  if (view.area === 'courses') return 'Học phần';
  if (view.area === 'my-teaching') return 'Lịch dạy của tôi';
  if (view.area === 'theses') return view.id === null ? 'Khóa luận tốt nghiệp' : 'Chi tiết khóa luận';
  if (view.area === 'councils') return 'Hội đồng bảo vệ';
  if (view.area === 'programs') return 'Chương trình đào tạo';
  if (view.area === 'syllabuses') return 'Đề cương học phần';
  if (view.area === 'my-research') return 'Nghiên cứu của tôi';
  if (view.area === 'outputs') return view.id === null ? 'Kê khai nghiên cứu' : 'Chi tiết công trình';
  if (view.area === 'student-projects') return view.id === null ? 'Sinh viên nghiên cứu' : 'Chi tiết đề tài';
  if (view.area === 'conferences') return view.id === null ? 'Hội thảo khoa học' : 'Chi tiết hội thảo';
  if (view.area === 'faculty-rules') return 'Hệ số và định mức';
  if (view.area === 'workloads') return 'Giờ cả năm';
  if (view.area === 'my-workload') return 'Giờ của tôi';
  if (view.area === 'requests') return view.id === null ? 'Đơn từ' : 'Chi tiết đơn từ';
  if (view.area === 'my-requests') return 'Đơn của tôi';
  if (view.area === 'delegations') return 'Ủy quyền';
  if (view.area === 'labs') return view.id === null ? 'Phòng và thiết bị' : 'Chi tiết phòng Lab';
  if (view.area === 'lab-bookings') return view.id === null ? 'Lịch đặt phòng' : 'Chi tiết lịch đặt phòng';
  if (view.area === 'equipment-reports') return view.id === null ? 'Phiếu báo hỏng' : 'Chi tiết phiếu báo hỏng';
  if (view.area === 'student-classes') return view.id === null ? 'Lớp sinh viên' : 'Chi tiết lớp sinh viên';
  if (view.area === 'student-results') return view.id === null ? 'Kết quả học tập' : 'Kết quả học tập sinh viên';
  if (view.area === 'scholarships') return 'Học bổng';
  if (view.area === 'grades') return view.courseId === null ? 'Phổ điểm' : 'Phổ điểm học phần';
  if (view.area === 'advising-notes') return view.id === null ? 'Sổ tay cố vấn' : 'Chi tiết ghi nhận sổ tay';
  if (view.lecturerId === null) return roleLabels.Lecturer;
  return view.lecturerId === session.id ? 'Hồ sơ của tôi' : 'Hồ sơ giảng viên';
}

/** The class that the styles of a feature start from. */
const frameClasses: Record<View['area'], string> = {
  dashboard: 'dashboard',
  administration: 'administration',
  notifications: 'notifications',
  history: 'history',
  account: 'profile-page',
  lecturers: 'lecturers',
  plans: 'teaching',
  courses: 'teaching',
  'my-teaching': 'teaching',
  theses: 'theses',
  councils: 'theses',
  outputs: 'research',
  'my-research': 'research',
  'student-projects': 'student-research',
  conferences: 'student-research',
  programs: 'curriculum',
  syllabuses: 'curriculum',
  'faculty-rules': 'workloads',
  workloads: 'workloads',
  'my-workload': 'workloads',
  requests: 'eoffice',
  'my-requests': 'eoffice',
  delegations: 'eoffice',
  labs: 'labs',
  'lab-bookings': 'labs',
  'equipment-reports': 'labs',
  'student-classes': 'advising',
  'student-results': 'advising',
  scholarships: 'advising',
  grades: 'advising',
  'advising-notes': 'advising',
};

function describeCurrent(view: View, session: Pick<Session, 'id'>): string {
  if (view.area === 'administration') return adminTabLabels[view.tab];
  if (view.area === 'plans' && view.planId !== null) return 'Bản phân công';
  return describeView(view, session);
}

export function describeFrame(
  view: View,
  session: { id: string; activeAssignment: Pick<Session['activeAssignment'], 'role' | 'facultyName'> },
): { className: string; area: string; current: string } {
  const { role, facultyName } = session.activeAssignment;
  const isSystemPage = view.area === 'history' || (view.area === 'administration' && role === 'Admin');
  return {
    className: frameClasses[view.area],
    area: isSystemPage ? 'Quản trị toàn trường' : facultyName ?? 'Toàn trường',
    current: describeCurrent(view, session),
  };
}
