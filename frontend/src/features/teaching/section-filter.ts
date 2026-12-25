import { hasWarning } from './teaching-api';
import type { Section } from './teaching-api';

export type SectionState = '' | 'unassigned' | 'warning';
export type SectionFilter = { search: string; weekday: string; state: SectionState };

export const emptySectionFilter: SectionFilter = { search: '', weekday: '', state: '' };

export function filterSections(sections: readonly Section[], { search, weekday, state }: SectionFilter): Section[] {
  const text = search.trim().toLocaleLowerCase('vi-VN');
  return sections.filter(section => {
    const words = [section.classCode, section.course.code, section.course.name, section.lecturer?.name ?? ''];
    if (text && !words.some(word => word.toLocaleLowerCase('vi-VN').includes(text))) return false;
    if (weekday && !section.sessions.some(session => String(session.weekday) === weekday)) return false;
    if (state === 'unassigned') return section.lecturer === null;
    return state !== 'warning' || hasWarning(section);
  });
}
