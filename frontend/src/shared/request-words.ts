/** Used by the E-Office screens and by the history of these records. */
export const requestKindLabels = {
  LEAVE: 'Nghỉ phép',
  TRAVEL: 'Công tác',
  CLASS_CHANGE: 'Đổi lịch giảng',
  PURCHASE: 'Mua sắm vật tư',
  REFERRAL: 'Giấy giới thiệu thực tập',
} as const;

export const requestStatusLabels = {
  DRAFT: 'Bản nháp',
  PENDING: 'Chờ duyệt',
  APPROVED: 'Đã duyệt',
  REJECTED: 'Bị từ chối',
  WITHDRAWN: 'Đã rút',
  CANCELLED: 'Đã hủy',
} as const;
