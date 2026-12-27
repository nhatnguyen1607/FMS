/** Puts the colon in while a person types. A dot, an "h" and a missing zero are fine too. */
export function shapeTypedTime(text: string): string {
  const parts = text.toLowerCase().replace(/[.h\s]/g, ':').replace(/[^\d:]/g, '').split(':').slice(0, 2);
  if (parts[0].length > 2) return `${parts[0].slice(0, 2)}:${(parts[0].slice(2) + (parts[1] ?? '')).slice(0, 2)}`;
  if (parts[1]) parts[1] = parts[1].slice(0, 2);
  return parts.join(':');
}

export const isTime = (text: string): boolean => /^([01]\d|2[0-3]):[0-5]\d$/.test(text);

/** "8:30" becomes "08:30". A text that is not a time yet stays as it is. */
export function completeTime(text: string): string {
  const full = /^\d:[0-5]\d$/.test(text) ? `0${text}` : text;
  return /^\d{1,2}$/.test(full) && Number(full) < 24 ? `${full.padStart(2, '0')}:00` : full;
}
