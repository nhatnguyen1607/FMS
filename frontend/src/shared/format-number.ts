const numbers = new Intl.NumberFormat('vi-VN');

export function formatNumber(value: number): string {
  return numbers.format(value);
}
