/** Without an id the list is shown. The id of a syllabus page is the one of its course. */
export type CurriculumView = { area: 'programs'; id: string | null } | { area: 'syllabuses'; id: string | null };

const pattern = /^\/(programs|syllabuses)(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function curriculumAddress({ area, id }: CurriculumView): string {
  return id === null ? `/${area}` : `/${area}/${id}`;
}

/** Null when the address is not about programmes or syllabuses. */
export function readCurriculumAddress(pathname: string): CurriculumView | null {
  const match = pattern.exec(pathname);
  if (match) return { area: match[1].toLowerCase() as CurriculumView['area'], id: match[2] ?? null };
  if (pathname.startsWith('/programs/')) return { area: 'programs', id: null };
  return pathname.startsWith('/syllabuses/') ? { area: 'syllabuses', id: null } : null;
}
