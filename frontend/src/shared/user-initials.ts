export function userInitials(name: string): string {
  const words = name
    .normalize('NFC')
    .replace(/\([^)]*\)|\[[^\]]*\]|\{[^}]*\}/gu, ' ')
    .match(/\p{L}+/gu) ?? [];
  return words
    .slice(-2)
    .map(word => Array.from(word)[0])
    .join('')
    .toLocaleUpperCase('vi-VN');
}
