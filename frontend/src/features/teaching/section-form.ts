import type { ClassType, Language, Section } from './teaching-api';

export type SessionValues = { weekday: string; firstPeriod: string; lastPeriod: string; room: string };
export type SectionValues = {
  courseId: string; classCode: string; studentCount: string; language: Language; classType: ClassType; sessions: SessionValues[];
};

export const emptySession: SessionValues = { weekday: '1', firstPeriod: '', lastPeriod: '', room: '' };
export const emptySection: SectionValues = {
  courseId: '', classCode: '', studentCount: '', language: 'VI', classType: 'STANDARD', sessions: [emptySession],
};

export function valuesOf(section: Section): SectionValues {
  return {
    courseId: section.course.id,
    classCode: section.classCode,
    studentCount: String(section.studentCount),
    language: section.language,
    classType: section.classType,
    sessions: section.sessions.map(({ weekday, firstPeriod, lastPeriod, room }) =>
      ({ weekday: String(weekday), firstPeriod: String(firstPeriod), lastPeriod: String(lastPeriod), room })),
  };
}

const isWholeNumber = (text: string) => /^\d+$/.test(text.trim());

/** The first problem of the form, or null when it can be sent. */
export function checkSection({ courseId, classCode, studentCount, sessions }: SectionValues): string | null {
  if (!courseId) return 'Hãy chọn học phần.';
  if (!classCode.trim()) return 'Hãy nhập mã lớp.';
  if (!isWholeNumber(studentCount)) return 'Hãy nhập sĩ số bằng số.';
  for (const [index, session] of sessions.entries()) {
    const name = `Buổi ${index + 1}`;
    if (!isWholeNumber(session.firstPeriod) || !isWholeNumber(session.lastPeriod)) return `${name}: hãy nhập tiết bắt đầu và tiết kết thúc.`;
    if (Number(session.firstPeriod) < 1 || Number(session.lastPeriod) < Number(session.firstPeriod)) return `${name}: tiết kết thúc phải từ tiết bắt đầu trở đi.`;
    if (!session.room.trim()) return `${name}: hãy nhập phòng.`;
  }
  return null;
}

export function sectionRequest({ courseId, classCode, studentCount, language, classType, sessions }: SectionValues) {
  return {
    courseId,
    classCode: classCode.trim(),
    studentCount: Number(studentCount),
    language,
    classType,
    sessions: sessions.map(({ weekday, firstPeriod, lastPeriod, room }) =>
      ({ weekday: Number(weekday), firstPeriod: Number(firstPeriod), lastPeriod: Number(lastPeriod), room: room.trim() })),
  };
}
