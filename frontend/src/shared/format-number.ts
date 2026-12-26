const numbers = new Intl.NumberFormat('vi-VN');

export function formatNumber(value: number): string {
  return numbers.format(value);
}

export function formatMoney(amount: number): string {
  return `${formatNumber(amount)} đồng`;
}

/** Shown for a number that the school has not decided yet. */
export const notConfigured = 'Chưa cấu hình';
