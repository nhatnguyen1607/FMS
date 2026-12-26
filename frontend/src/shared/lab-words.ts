/** Used by the Labs screens and by the history of these records. */
export const roomStateLabels = {
  inUse: 'Đang dùng',
  stopped: 'Ngừng dùng',
} as const;

export const equipmentConditionLabels = {
  WORKING: 'Dùng tốt',
  BROKEN: 'Đang hỏng',
} as const;

export const bookingStatusLabels = {
  PENDING: 'Chờ duyệt',
  APPROVED: 'Đã duyệt',
  REJECTED: 'Bị từ chối',
  CANCELLED: 'Đã hủy',
} as const;

export const reportStatusLabels = {
  NEW: 'Mới',
  IN_PROGRESS: 'Đang xử lý',
  DONE: 'Đã xong',
} as const;
