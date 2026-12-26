export const researchCategories = {
  ISI_Q12: 'Bài báo ISI Q1, Q2',
  ISI_Q34: 'Bài báo ISI Q3, Q4',
  SCOPUS: 'Bài báo Scopus',
  DOMESTIC: 'Bài báo trong nước',
  PROJECT: 'Đề tài',
  BOOK: 'Giáo trình',
} as const;

export const researchHoursPrefix = 'RESEARCH_HOURS_';

const names: Record<string, string> = {
  QUOTA: 'Định mức do Phòng Tổ chức gửi',
  HOURS_PER_CREDIT: 'Số giờ cho mỗi tín chỉ',
  K_SIZE: 'Hệ số sĩ số lớp',
  K_LANG_VI: 'Hệ số lớp dạy bằng tiếng Việt',
  K_LANG_EN: 'Hệ số lớp dạy bằng tiếng Anh',
  THESIS_HOURS: 'Số giờ cho mỗi khóa luận',
  SUPERVISED_THESES: 'Số khóa luận tối đa một giảng viên hướng dẫn',
  THESIS_WEIGHT_SUPERVISOR: 'Trọng số điểm hướng dẫn',
  THESIS_WEIGHT_REVIEWER: 'Trọng số điểm phản biện',
  THESIS_WEIGHT_COUNCIL: 'Trọng số điểm hội đồng',
  PASS_MARK: 'Mức điểm đạt',
  LEAD_AUTHOR_SHARE: 'Tỷ lệ giờ của tác giả chính',
  INDEXED_PAPER_TARGET: 'Chỉ tiêu bài ISI và Scopus trong năm',
  ...Object.fromEntries(Object.entries(researchCategories).map(([id, name]) => [`${researchHoursPrefix}${id}`, `Số giờ cho loại ${name}`])),
};

/** The name of a number that the faculty or the personnel office decides. */
export function nameNumber(code: string): string {
  return names[code] ?? code;
}

/** The numbers that still have to be decided, in one sentence. */
export function describeMissing(codes: readonly string[]): string {
  return codes.map(nameNumber).join('; ');
}
