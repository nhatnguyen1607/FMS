export const goneRecordText = 'Dữ liệu không còn';
export const switchScopeText = 'Đổi phạm vi làm việc để mở';
export const unknownNotificationText = 'Có cập nhật mới';

export const notificationKinds: Record<string, string> = {
  'faculty_rules.saved': 'Hệ số và định mức đã được cập nhật, đang chờ Trưởng khoa duyệt.',
  'faculty_rules.approved': 'Hệ số và định mức đã được Trưởng khoa duyệt.',
  'workload.closed': 'Giờ chuẩn cả năm học của bạn đã được chốt.',
  'research.waiting': 'Có công trình nghiên cứu đang chờ Giáo vụ Khoa kiểm tra.',
  'research.verified': 'Công trình nghiên cứu đã được xác nhận minh chứng và chờ duyệt.',
  'research.approved': 'Công trình nghiên cứu đã được duyệt.',
  'research.returned': 'Công trình nghiên cứu bị trả lại để bổ sung.',
  'research.join_requested': 'Có yêu cầu liên kết đồng tác giả đang chờ bạn xác nhận.',
  'research.join_declined': 'Yêu cầu liên kết vào công trình nghiên cứu của bạn đã bị từ chối.',
  'research.author_joined': 'Yêu cầu liên kết vào công trình nghiên cứu của bạn đã được xác nhận.',
  'research.author_left': 'Có đồng tác giả vừa rút tên khỏi công trình nghiên cứu.',
  'syllabus.waiting': 'Có đề cương học phần đang chờ duyệt.',
  'syllabus.approved': 'Đề cương học phần đã được duyệt.',
  'syllabus.returned': 'Đề cương học phần bị trả lại để chỉnh sửa.',
  'teaching_plan.opened': 'Đã mở bản phân công giảng dạy cho học kỳ mới.',
  'teaching_plan.submitted': 'Bản phân công giảng dạy đã được gửi chờ Trưởng khoa duyệt.',
  'teaching_plan.approved': 'Bản phân công giảng dạy đã được Trưởng khoa duyệt.',
  'teaching_plan.rejected': 'Bản phân công giảng dạy bị từ chối.',
  'teaching_plan.reopened': 'Bản phân công giảng dạy đã được mở lại.',
  'teaching_plan.assigned': 'Lịch dạy của bạn đã được Trưởng khoa duyệt.',
  'teaching_plan.adjusted': 'Trưởng khoa đã đổi giảng viên một lớp trong bản phân công đã duyệt.',
  'course_section.reassigned': 'Lớp này đã được đổi giảng viên. Hãy xem lại lịch dạy của bạn.',
  'thesis.registered': 'Bạn được phân công hướng dẫn một khóa luận tốt nghiệp.',
  'thesis.supervisor_changed': 'Giảng viên hướng dẫn của khóa luận đã được thay đổi.',
  'thesis.reviewer_chosen': 'Bạn được phân công phản biện một khóa luận tốt nghiệp.',
  'thesis.reviewer_changed': 'Giảng viên phản biện của khóa luận đã được thay đổi.',
  'thesis.draft_submitted': 'Bản thảo khóa luận đã được nộp, đang chờ kiểm tra đạo văn.',
  'thesis.plagiarism_too_high': 'Tỷ lệ trùng lặp của bản thảo khóa luận vượt mức 20%.',
  'thesis.scored': 'Điểm bảo vệ khóa luận đã được nhập.',
  'thesis.graded': 'Khóa luận đã có điểm tổng kết và kết quả.',
  'thesis.failed': 'Khóa luận được ghi nhận không đạt.',
  'thesis.fail_undone': 'Kết quả không đạt của khóa luận đã được Trưởng khoa hoàn tác.',
  'thesis.cancelled': 'Đăng ký khóa luận đã bị hủy.',
  'thesis_council.submitted': 'Hội đồng bảo vệ đã được gửi chờ Trưởng khoa duyệt.',
  'thesis_council.approved': 'Hội đồng bảo vệ đã được Trưởng khoa duyệt.',
  'thesis_council.rejected': 'Hội đồng bảo vệ bị từ chối.',
  'thesis_council.reopened': 'Hội đồng bảo vệ đã được mở lại.',
  'request.waiting': 'Có đơn từ đang chờ bạn duyệt.',
  'request.forwarded': 'Đơn của bạn đã qua bước duyệt đầu tiên và chuyển đến Trưởng khoa.',
  'request.approved': 'Đơn của bạn đã được duyệt.',
  'request.rejected': 'Đơn từ đã bị từ chối.',
  'request.withdrawn': 'Một đơn đang chờ duyệt đã được người tạo rút lại.',
  'request.edited': 'Đơn của bạn đã được cập nhật.',
  'request.waiting_edited': 'Một đơn đang chờ bạn duyệt vừa được sửa. Hãy xem lại trước khi quyết định.',
  'request.decided_in_place': 'Một đơn chờ bạn quá 48 giờ đã được Trưởng khoa duyệt thay.',
  'request.cancel_requested': 'Có yêu cầu hủy một đơn đã duyệt đang chờ bạn xác nhận.',
  'request.cancelled': 'Một đơn đã duyệt đã được hủy.',
  'request.cancel_refused': 'Yêu cầu hủy đơn của bạn không được chấp nhận, đơn vẫn có hiệu lực.',
  'delegation.created': 'Bạn được Trưởng khoa ủy quyền. Nếu được giao mọi việc, hãy chọn vai trò Trưởng khoa ở đầu trang.',
  'delegation.ended': 'Ủy quyền của bạn đã kết thúc.',
  'lab_booking.waiting': 'Có lịch đặt phòng Lab đang chờ bạn duyệt.',
  'lab_booking.approved': 'Lịch đặt phòng Lab của bạn đã được duyệt.',
  'lab_booking.rejected': 'Lịch đặt phòng Lab của bạn đã bị từ chối.',
  'lab_booking.edited': 'Lịch đặt phòng Lab đã được cập nhật.',
  'lab_booking.cancelled': 'Một lịch đặt phòng Lab đã được hủy.',
  'equipment_report.created': 'Có phiếu báo hỏng thiết bị phòng Lab mới.',
  'equipment_report.started': 'Phiếu báo hỏng thiết bị của bạn đang được xử lý.',
  'equipment_report.finished': 'Phiếu báo hỏng thiết bị của bạn đã được xử lý xong.',
  'class_adviser.received': 'Bạn được phân công làm cố vấn học tập của một lớp sinh viên.',
  'class_warnings.received': 'Lớp bạn cố vấn vừa có cập nhật danh sách cảnh báo học vụ.',
  'student_project.waiting': 'Có đề tài sinh viên nghiên cứu đang chờ bạn duyệt.',
  'student_project.approved': 'Đề tài sinh viên nghiên cứu của bạn đã được duyệt.',
  'student_project.returned': 'Đề tài sinh viên nghiên cứu bị trả lại để chỉnh sửa.',
  'student_project.submitted': 'Có đề tài sinh viên nghiên cứu đã nộp báo cáo và chờ nghiệm thu.',
  'student_project.finished': 'Đề tài sinh viên nghiên cứu đã có kết quả nghiệm thu.',
  'student_project.corrected': 'Kết quả nghiệm thu đề tài sinh viên nghiên cứu của bạn đã được sửa.',
  'conference.waiting': 'Có kế hoạch hội thảo khoa học đang chờ bạn duyệt.',
  'conference.approved': 'Kế hoạch hội thảo khoa học của bạn đã được duyệt.',
  'conference.returned': 'Kế hoạch hội thảo khoa học bị trả lại để chỉnh sửa.',
};

export function describeNotification(kind: string): string {
  return notificationKinds[kind] ?? unknownNotificationText;
}

export function formatUnreadBadge(count: number): string {
  if (count <= 0) return '';
  return count > 99 ? '99+' : String(count);
}

export function describeUnreadBell(count: number): string {
  return count > 0 ? `Thông báo, ${count} chưa đọc` : 'Thông báo';
}
