export const advisingEntryKindLabels = {
  CLASS_MEETING: 'Họp lớp',
  COUNSELLING: 'Tư vấn học tập',
} as const;

export type AdvisingEntryKind = keyof typeof advisingEntryKindLabels;
