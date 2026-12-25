const numbers = new Intl.NumberFormat('vi-VN');

export function formatNumber(value: number): string {
  return numbers.format(value);
}

/** Shown for a number that the school has not decided yet. */
export const notConfigured = 'Chưa cấu hình';
