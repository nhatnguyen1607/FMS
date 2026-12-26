import { researchCategories } from '../../shared/faculty-numbers';
import {
  bookingStatusLabels,
  equipmentConditionLabels,
  reportStatusLabels,
  roomStateLabels,
} from '../../shared/lab-words';
import { reviewStatuses } from '../../shared/review-statuses';
import { requestKindLabels, requestStatusLabels } from '../../shared/request-words';
import { roleLabels } from '../../shared/roles';
import { portfolioLabels } from '../../shared/session';
import { schoolDataLabels } from '../../shared/school-data-words';
import { studentResearchStateLabels } from '../../shared/student-research-words';
import { studyStatusLabels } from '../../shared/student-status';
import type { HistorySource } from './history-api';

export const hiddenValuesNotice = 'Định mức và giờ chỉ Trưởng khoa và người đó được xem.';
export const hiddenAdvisingNotice = 'Nội dung sổ tay được đọc trong mục Sổ tay cố vấn.';
export const missingRecordText = 'Dữ liệu đã xóa';
export const missingFileText = 'Tệp đã xóa';
export const hiddenCodeText = 'Mã kỹ thuật (không hiển thị)';
export const otherFieldText = 'Thông tin khác';

/** Fields that repeat what another field already says in words. */
export const technicalFields: ReadonlySet<string> = new Set(['semesterCode']);

export const sourceOptions: readonly { value: HistorySource; label: string }[] = [
  { value: 'person', label: 'Người dùng' },
  { value: 'system', label: 'Dữ liệu các phòng' },
  { value: '', label: 'Tất cả' },
];

export const recordTypeLabels = {
  users: 'Người dùng',
  assignments: 'Quyền truy cập',
  faculties: 'Khoa',
  departments: 'Bộ môn',
  semesters: 'Học kỳ',
  majors: 'Ngành học',
  courses: 'Học phần',
  students: 'Sinh viên',
  student_classes: 'Lớp sinh viên',
  programs: 'Chương trình đào tạo',
  lecturer_profiles: 'Hồ sơ giảng viên',
  lecturer_qualifications: 'Bằng cấp và chứng chỉ',
  faculty_rules: 'Hệ số và định mức',
  lecturer_workloads: 'Giờ chuẩn cả năm',
  teaching_plans: 'Phân công giảng dạy',
  course_sections: 'Lớp học phần',
  theses: 'Khóa luận tốt nghiệp',
  thesis_councils: 'Hội đồng bảo vệ',
  research_outputs: 'Công trình nghiên cứu',
  student_projects: 'Đề tài sinh viên nghiên cứu',
  conferences: 'Hội thảo khoa học',
  syllabuses: 'Đề cương học phần',
  requests: 'Đơn từ',
  delegations: 'Ủy quyền của Trưởng khoa',
  lab_rooms: 'Phòng Lab',
  lab_equipment: 'Thiết bị phòng Lab',
  lab_bookings: 'Lịch đặt phòng Lab',
  equipment_reports: 'Phiếu báo hỏng thiết bị',
  advising_entries: 'Sổ tay cố vấn',
  school_data: 'Dữ liệu các phòng',
  report_exports: 'Báo cáo đã xuất',
  files: 'Tệp đã tải',
  sign_ins: 'Đăng nhập và đăng xuất',
} as const;

export type RecordType = keyof typeof recordTypeLabels;

/** Sign-ins and downloads are many, so the list leaves them out until somebody asks for them. */
export const everyTypeLabels = {
  '': 'Tất cả thay đổi dữ liệu',
  all: 'Tất cả, gồm đăng nhập và tải tệp',
} as const;

export const actionLabels: Record<string, string> = {
  'user.first_sign_in': 'Đăng nhập lần đầu',
  'user.blocked': 'Khóa tài khoản',
  'user.unblocked': 'Mở khóa tài khoản',
  'user.department_changed': 'Đổi Bộ môn làm việc',
  'user.received': 'Nhận thông tin người dùng',
  'assignment.granted': 'Cấp quyền',
  'assignment.revoked': 'Thu hồi quyền',
  'faculty.received': 'Nhận dữ liệu Khoa',
  'department.received': 'Nhận dữ liệu Bộ môn',
  'semester.received': 'Nhận dữ liệu học kỳ',
  'course.received': 'Nhận dữ liệu học phần',
  'student.received': 'Nhận dữ liệu sinh viên',
  'student.status_received': 'Cập nhật tình trạng học tập của sinh viên',
  'student_class.received': 'Nhận dữ liệu lớp sinh viên',
  'student.class_received': 'Cập nhật lớp của sinh viên',
  'class_adviser.received': 'Nhận cố vấn học tập',
  'class_adviser.removed': 'Bỏ cố vấn học tập',
  'course_results.received': 'Nhận kết quả học phần',
  'student_semesters.received': 'Nhận tổng kết học kỳ',
  'scholarships.received': 'Nhận danh sách học bổng',
  'advising_entry.created': 'Ghi sổ tay cố vấn',
  'advising_entry.edited': 'Sửa sổ tay cố vấn',
  'school_data.received': 'Nạp dữ liệu các phòng',
  'school_data.refused': 'Nạp dữ liệu các phòng nhưng có lỗi',
  'major.received': 'Nhận dữ liệu ngành học',
  'program.received': 'Nhận chương trình đào tạo',
  'program.courses_received': 'Cập nhật học phần của chương trình',
  'program.outcomes_received': 'Cập nhật chuẩn đầu ra của chương trình',
  'lecturer.research_changed': 'Cập nhật hướng nghiên cứu',
  'lecturer.titles_received': 'Nhận học hàm, học vị',
  'qualification.created': 'Thêm bằng cấp, chứng chỉ',
  'qualification.updated': 'Cập nhật bằng cấp, chứng chỉ',
  'qualification.deleted': 'Xóa bằng cấp, chứng chỉ',
  'faculty_rules.saved': 'Lưu hệ số và định mức',
  'faculty_rules.approved': 'Duyệt hệ số và định mức',
  'workload.quota_received': 'Nhận định mức giờ',
  'workload.closed': 'Chốt giờ năm học',
  'teaching_plan.opened': 'Mở bản phân công',
  'teaching_plan.submitted': 'Gửi bản phân công',
  'teaching_plan.approved': 'Duyệt bản phân công',
  'teaching_plan.rejected': 'Từ chối bản phân công',
  'teaching_plan.reopened': 'Mở lại bản phân công',
  'course_section.received': 'Nhận lớp học phần',
  'course_section.removed': 'Bỏ lớp học phần',
  'course_section.assigned': 'Phân công giảng viên',
  'course_section.reassigned': 'Đổi giảng viên lớp đã duyệt',
  'thesis.registered': 'Đăng ký khóa luận',
  'thesis.changed': 'Cập nhật đề tài khóa luận',
  'thesis.reviewer_chosen': 'Chọn giảng viên phản biện',
  'thesis.deadlines_set': 'Đặt hạn các mốc khóa luận',
  'thesis.outline_approved': 'Duyệt đề cương khóa luận',
  'thesis.draft_submitted': 'Nộp bản thảo khóa luận',
  'thesis.plagiarism_checked': 'Kiểm tra đạo văn',
  'thesis.scored': 'Nhập điểm khóa luận',
  'thesis.graded': 'Chấm điểm tổng kết khóa luận',
  'thesis.failed': 'Ghi nhận khóa luận không đạt',
  'thesis.fail_undone': 'Hoàn tác kết quả không đạt',
  'thesis.cancelled': 'Hủy đăng ký khóa luận',
  'thesis_council.created': 'Tạo hội đồng bảo vệ',
  'thesis_council.changed': 'Cập nhật hội đồng bảo vệ',
  'thesis_council.submitted': 'Gửi hội đồng bảo vệ',
  'thesis_council.approved': 'Duyệt hội đồng bảo vệ',
  'thesis_council.rejected': 'Từ chối hội đồng bảo vệ',
  'thesis_council.reopened': 'Mở lại hội đồng bảo vệ',
  'research.declared': 'Kê khai công trình',
  'research.edited': 'Sửa kê khai công trình',
  'research.author_joined': 'Liên kết làm đồng tác giả',
  'research.author_left': 'Rút tên khỏi công trình',
  'research.verified': 'Xác nhận minh chứng',
  'research.approved': 'Duyệt công trình',
  'research.returned': 'Trả lại công trình',
  'student_project.created': 'Đăng ký đề tài sinh viên nghiên cứu',
  'student_project.edited': 'Sửa đề tài sinh viên nghiên cứu',
  'student_project.endorsed': 'Duyệt sơ bộ đề tài sinh viên nghiên cứu',
  'student_project.approved': 'Duyệt đề tài sinh viên nghiên cứu',
  'student_project.returned': 'Trả lại đề tài sinh viên nghiên cứu',
  'student_project.submitted': 'Nộp báo cáo đề tài sinh viên nghiên cứu',
  'student_project.finished': 'Ghi kết quả nghiệm thu đề tài sinh viên nghiên cứu',
  'student_project.corrected': 'Sửa kết quả nghiệm thu đề tài sinh viên nghiên cứu',
  'conference.created': 'Lập kế hoạch hội thảo khoa học',
  'conference.edited': 'Sửa kế hoạch hội thảo khoa học',
  'conference.endorsed': 'Duyệt sơ bộ hội thảo khoa học',
  'conference.approved': 'Duyệt hội thảo khoa học',
  'conference.returned': 'Trả lại hội thảo khoa học',
  'conference.proceedings_added': 'Cập nhật kỷ yếu hội thảo khoa học',
  'syllabus.created': 'Tạo bản nháp đề cương',
  'syllabus.edited': 'Sửa đề cương',
  'syllabus.submitted': 'Gửi duyệt đề cương',
  'syllabus.approved': 'Duyệt đề cương',
  'syllabus.returned': 'Trả lại đề cương',
  'request.created': 'Tạo đơn từ',
  'request.edited': 'Sửa đơn từ',
  'request.submitted': 'Gửi duyệt đơn từ',
  'request.approved': 'Duyệt đơn từ',
  'request.rejected': 'Từ chối đơn từ',
  'request.withdrawn': 'Rút đơn từ',
  'request.cancel_requested': 'Xin hủy đơn đã duyệt',
  'request.cancelled': 'Hủy đơn đã duyệt',
  'request.cancel_refused': 'Không chấp nhận hủy đơn',
  'delegation.created': 'Ủy quyền cho Phó Trưởng khoa',
  'delegation.ended': 'Kết thúc ủy quyền cho Phó Trưởng khoa',
  'delegation.expired': 'Ghi nhận ủy quyền hết hạn',
  'lab_room.created': 'Thêm phòng Lab',
  'lab_room.edited': 'Sửa phòng Lab',
  'lab_room.deleted': 'Xóa phòng Lab',
  'lab_equipment.created': 'Thêm thiết bị phòng Lab',
  'lab_equipment.edited': 'Sửa thiết bị phòng Lab',
  'lab_equipment.deleted': 'Xóa thiết bị phòng Lab',
  'lab_booking.created': 'Đặt phòng Lab',
  'lab_booking.edited': 'Sửa lịch đặt phòng Lab',
  'lab_booking.approved': 'Duyệt lịch đặt phòng Lab',
  'lab_booking.rejected': 'Từ chối lịch đặt phòng Lab',
  'lab_booking.cancelled': 'Hủy lịch đặt phòng Lab',
  'equipment_report.created': 'Báo hỏng thiết bị phòng Lab',
  'equipment_report.started': 'Nhận xử lý phiếu báo hỏng thiết bị',
  'equipment_report.finished': 'Hoàn thành phiếu báo hỏng thiết bị',
  'user.signed_in': 'Đăng nhập',
  'user.signed_out': 'Đăng xuất',
  'user.sign_in_refused': 'Bị từ chối đăng nhập',
  'file.downloaded': 'Tải tệp PDF',
  'report.exported': 'Xuất báo cáo Excel',
};

const fieldLabels: Record<string, string> = {
  email: 'Email',
  staffCode: 'Mã cán bộ',
  code: 'Mã',
  status: 'Trạng thái',
  role: 'Vai trò',
  userId: 'Người dùng',
  facultyId: 'Khoa',
  departmentId: 'Bộ môn',
  portfolio: 'Mảng phụ trách',
  startsOn: 'Ngày bắt đầu',
  endsOn: 'Ngày kết thúc',
  credits: 'Số tín chỉ',
  majorId: 'Ngành học',
  firstCohort: 'Khóa áp dụng đầu tiên',
  courseId: 'Học phần',
  knowledgeBlock: 'Khối kiến thức',
  plannedSemester: 'Học kỳ dự kiến',
  courses: 'Danh sách học phần',
  content: 'Nội dung',
  researchInterests: 'Hướng nghiên cứu',
  kind: 'Loại',
  fieldOfStudy: 'Chuyên ngành',
  issuer: 'Nơi cấp',
  issuedYear: 'Năm cấp',
  academicRank: 'Học hàm',
  degree: 'Học vị',
  teaching: 'Định mức giảng dạy',
  research: 'Định mức nghiên cứu',
  reduction: 'Giảm trừ',
  academicYear: 'Năm học',
  rules: 'Hệ số và định mức',
  numbers: 'Số giờ',
  semesterId: 'Học kỳ',
  note: 'Ghi chú',
  reason: 'Lý do',
  classCode: 'Lớp học phần',
  studentCount: 'Sĩ số',
  language: 'Ngôn ngữ',
  classType: 'Loại lớp',
  sessions: 'Lịch học',
  lecturerId: roleLabels.Lecturer,
  overloadReason: 'Giải trình vượt giờ',
  studentId: 'Sinh viên',
  studyStatus: 'Tình trạng học tập',
  statusDecidedOn: 'Ngày quyết định',
  statusSemesterId: 'Học kỳ quyết định',
  classId: 'Lớp sinh viên',
  cohort: 'Khóa học',
  added: 'Số bản ghi thêm mới',
  changed: 'Số bản ghi cập nhật',
  removed: 'Số bản ghi gỡ bỏ',
  titleVi: 'Tên đề tài tiếng Việt',
  titleEn: 'Tên đề tài tiếng Anh',
  supervisorId: 'Giảng viên hướng dẫn',
  reviewerId: 'Giảng viên phản biện',
  deadlines: 'Hạn các mốc',
  step: 'Mốc',
  fileId: 'Tệp đính kèm',
  plagiarismRate: 'Tỷ lệ trùng lặp',
  passes: 'Kết quả kiểm tra',
  supervisor: 'Điểm hướng dẫn',
  reviewer: 'Điểm phản biện',
  council: 'Điểm hội đồng',
  final: 'Điểm tổng kết',
  defendsAt: 'Thời gian bảo vệ',
  room: 'Phòng',
  members: 'Thành viên hội đồng',
  thesisIds: 'Danh sách khóa luận',
  category: 'Loại công trình',
  doiOrCode: 'DOI hoặc mã số đề tài',
  issnIsbn: 'ISSN hoặc ISBN',
  totalAuthors: 'Tổng số tác giả',
  authors: 'Tác giả đã liên kết',
  versionNo: 'Phiên bản',
  changeNote: 'Nội dung thay đổi',
  outcomes: 'Chuẩn đầu ra',
  amount: 'Số tiền',
  classChange: 'Chi tiết đổi lịch giảng',
  oldDate: 'Ngày học cũ',
  oldFirstPeriod: 'Tiết bắt đầu cũ',
  oldLastPeriod: 'Tiết kết thúc cũ',
  newDate: 'Ngày học mới',
  newFirstPeriod: 'Tiết bắt đầu mới',
  newLastPeriod: 'Tiết kết thúc mới',
  newRoom: 'Phòng học mới',
  stepNo: 'Bước duyệt',
  byDelegation: 'Theo ủy quyền',
  inPlace: 'Duyệt thay Trưởng Bộ môn',
  covers: 'Việc được ủy quyền',
  viceDeanId: roleLabels.ViceDean,
  delegatedBy: 'Người ủy quyền',
  endedAt: 'Thời điểm kết thúc',
  capacity: 'Sức chứa',
  inUse: 'Trạng thái sử dụng',
  roomId: 'Phòng Lab',
  quantity: 'Số lượng',
  condition: 'Tình trạng thiết bị',
  usedOn: 'Ngày sử dụng',
  firstPeriod: 'Tiết bắt đầu',
  lastPeriod: 'Tiết kết thúc',
  purpose: 'Mục đích sử dụng',
  peopleCount: 'Số người sử dụng',
  reviewNote: 'Lý do từ chối',
  description: 'Mô tả hỏng hóc',
  outcome: 'Kết quả xử lý',
  result: 'Kết quả',
  report: 'Báo cáo',
  dueOn: 'Hạn nghiệm thu',
  heldOn: 'Ngày tổ chức',
  place: 'Địa điểm',
  state: 'Trạng thái',
  returnReason: 'Lý do trả lại',
  reportFile: 'Báo cáo nghiệm thu',
  correctionReason: 'Lý do sửa kết quả',
  planFile: 'Kế hoạch hội thảo',
  proceedingsFile: 'Kỷ yếu hội thảo',
  leader: 'Trưởng nhóm',
  fileName: 'Tên tệp',
  rows: 'Số dòng',
  recordType: 'Loại dữ liệu',
  recordId: 'Tệp của',
  refusal: 'Lý do từ chối',
  received: 'Số dòng đã nhận',
  problems: 'Lỗi trong tệp',
  problemCount: 'Số lỗi',
};

export const refusalLabels: Record<string, string> = {
  BLOCKED: 'Tài khoản đã bị khóa',
  NO_ROLE: 'Tài khoản chưa được cấp quyền',
  OTHER_GOOGLE_ACCOUNT: 'Email đã gắn với một tài khoản Google khác',
  NOT_SCHOOL_ACCOUNT: 'Không phải tài khoản Google của Trường',
};

export const accountStatusLabels: Record<string, string> = {
  ACTIVE: 'Đang hoạt động',
  BLOCKED: 'Đã khóa',
};

export const planStatusLabels: Record<string, string> = {
  ...Object.fromEntries(Object.entries(reviewStatuses).map(([key, value]) => [key, value.label])),
  SYNCED_SIS: 'Đã chuyển SIS',
};

export const thesisStatusLabels: Record<string, string> = {
  IN_PROGRESS: 'Đang thực hiện',
  PASSED: 'Đạt',
  FAILED: 'Không đạt',
};

export const researchStatusLabels: Record<string, string> = {
  PENDING: 'Chờ kiểm tra',
  VERIFIED: 'Đã xác nhận',
  APPROVED: 'Đã duyệt',
  REJECTED: 'Cần bổ sung',
};

const studentResearchStatuses: Record<string, string> = studentResearchStateLabels;

export const syllabusStatusLabels: Record<string, string> = {
  NONE: 'Chưa có',
  DRAFT: 'Đang soạn',
  HEAD_REVIEW: `Chờ ${roleLabels.DepartmentHead}`,
  VICE_DEAN_REVIEW: `Chờ ${roleLabels.ViceDean} Đào tạo`,
  DEAN_REVIEW: `Chờ ${roleLabels.Dean}`,
  APPROVED: 'Đã duyệt',
  RETURNED: 'Bị trả lại',
};

const requestKinds: Record<string, string> = requestKindLabels;
export const requestStatuses: Record<string, string> = requestStatusLabels;
export const labBookingStatuses: Record<string, string> = bookingStatusLabels;
export const equipmentReportStatuses: Record<string, string> = reportStatusLabels;
export const equipmentConditionNames: Record<string, string> = equipmentConditionLabels;
export const labRoomStateNames = roomStateLabels;
export const studyStatusNames: Record<string, string> = studyStatusLabels;

export const academicRankLabels: Record<string, string> = {
  GS: 'Giáo sư',
  PGS: 'Phó Giáo sư',
};

export const degreeLabels: Record<string, string> = {
  TSKH: 'Tiến sĩ khoa học',
  TS: 'Tiến sĩ',
  THS: 'Thạc sĩ',
  CN: 'Cử nhân',
};

export const qualificationKindLabels: Record<string, string> = {
  EDUCATION: 'Bằng cấp',
  LANGUAGE: 'Ngoại ngữ',
  PEDAGOGY: 'Sư phạm',
};

export const languageLabels: Record<string, string> = {
  VI: 'Tiếng Việt',
  EN: 'Tiếng Anh',
};

export const classTypeLabels: Record<string, string> = {
  STANDARD: 'Lớp thường',
  CLC: 'Lớp chất lượng cao',
};

export const authorRoleLabels: Record<string, string> = {
  FIRST_CORR: 'Tác giả chính hoặc liên hệ',
  CO_AUTHOR: 'Đồng tác giả',
};

export const councilRoleLabels: Record<string, string> = {
  CHAIR: 'Chủ tịch',
  SECRETARY: 'Thư ký',
  MEMBER: 'Ủy viên',
};

export const categoryLabels: Record<string, string> = researchCategories;
export const portfolioTextLabels: Record<string, string> = portfolioLabels;
export const milestoneNames = ['Đề cương', 'Bản thảo', 'Kiểm tra đạo văn', 'Bảo vệ'] as const;

export function describeRecordType(type: string): string {
  return (recordTypeLabels as Record<string, string>)[type] ?? 'Dữ liệu khác';
}

export function describeAction(action: string): string {
  return actionLabels[action] ?? 'Thao tác khác';
}

export function describeField(key: string, recordType?: string): string {
  if (key === 'name') {
    if (recordType === 'conferences') return 'Tên hội thảo';
    return recordType === 'users' || recordType === 'students' ? 'Họ và tên' : 'Tên';
  }
  if (key === 'title') {
    if (recordType === 'student_projects') return 'Tên đề tài';
    if (recordType === 'research_outputs') return 'Tên công trình';
    if (recordType === 'requests') return 'Tiêu đề';
    return 'Tên bằng cấp, chứng chỉ';
  }
  if (recordType === 'school_data' && key in schoolDataLabels) return schoolDataLabels[key];
  if (key === 'members' && recordType === 'student_projects') return 'Nhóm sinh viên';
  if (key === 'fileId' && recordType === 'student_projects') return 'Biên bản nghiệm thu';
  return fieldLabels[key] ?? otherFieldText;
}

export function describeStatus(status: string, recordType?: string): string {
  if (recordType === 'users') return accountStatusLabels[status] ?? status;
  if (recordType === 'teaching_plans' || recordType === 'thesis_councils') return planStatusLabels[status] ?? status;
  if (recordType === 'theses') return thesisStatusLabels[status] ?? status;
  if (recordType === 'research_outputs') return researchStatusLabels[status] ?? status;
  if (recordType === 'student_projects' || recordType === 'conferences') return studentResearchStatuses[status] ?? status;
  if (recordType === 'syllabuses') return syllabusStatusLabels[status] ?? status;
  if (recordType === 'requests') return requestStatuses[status] ?? status;
  if (recordType === 'lab_bookings') return labBookingStatuses[status] ?? status;
  if (recordType === 'equipment_reports') return equipmentReportStatuses[status] ?? status;
  return accountStatusLabels[status]
    ?? planStatusLabels[status]
    ?? thesisStatusLabels[status]
    ?? researchStatusLabels[status]
    ?? studentResearchStatuses[status]
    ?? syllabusStatusLabels[status]
    ?? requestStatuses[status]
    ?? labBookingStatuses[status]
    ?? equipmentReportStatuses[status]
    ?? status;
}

export function describeHiddenValues(recordType: string): string {
  return recordType === 'advising_entries' ? hiddenAdvisingNotice : hiddenValuesNotice;
}

export function describeKind(kind: string, recordType?: string): string {
  if (recordType === 'requests') return requestKinds[kind] ?? kind;
  return qualificationKindLabels[kind] ?? requestKinds[kind] ?? kind;
}

export function describeRole(role: string): string {
  return (roleLabels as Record<string, string>)[role]
    ?? authorRoleLabels[role]
    ?? councilRoleLabels[role]
    ?? role;
}
