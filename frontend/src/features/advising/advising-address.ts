const classesBase = '/student-classes';
const resultsBase = '/student-results';
const scholarshipsBase = '/scholarships';
const gradesBase = '/grades';
const notesBase = '/advising-notes';

export type AdvisingView =
  | { area: 'student-classes'; id: string | null }
  | { area: 'student-results'; id: string | null }
  | { area: 'scholarships' }
  | { area: 'grades'; courseId: string | null; semesterId: string | null }
  | { area: 'advising-notes'; id: string | null };

const uuidPattern = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
const classesPattern = /^\/student-classes(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const resultsPattern = /^\/student-results(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const scholarshipsPattern = /^\/scholarships\/?$/i;
const gradesPattern = /^\/grades(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const notesPattern = /^\/advising-notes(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function advisingAddress(view: AdvisingView): string {
  if (view.area === 'student-classes') return view.id === null ? classesBase : `${classesBase}/${view.id}`;
  if (view.area === 'student-results') return view.id === null ? resultsBase : `${resultsBase}/${view.id}`;
  if (view.area === 'scholarships') return scholarshipsBase;
  if (view.area === 'advising-notes') return view.id === null ? notesBase : `${notesBase}/${view.id}`;
  if (view.courseId === null) return gradesBase;
  const query = view.semesterId ? `?${new URLSearchParams({ semesterId: view.semesterId })}` : '';
  return `${gradesBase}/${view.courseId}${query}`;
}

export function readAdvisingAddress(path: string, search = ''): AdvisingView | null {
  const classMatch = classesPattern.exec(path);
  if (classMatch) return { area: 'student-classes', id: classMatch[1] ?? null };
  if (path.startsWith(`${classesBase}/`)) return { area: 'student-classes', id: null };

  const resultMatch = resultsPattern.exec(path);
  if (resultMatch) return { area: 'student-results', id: resultMatch[1] ?? null };
  if (path.startsWith(`${resultsBase}/`)) return { area: 'student-results', id: null };

  if (scholarshipsPattern.test(path) || path.startsWith(`${scholarshipsBase}/`)) {
    return { area: 'scholarships' };
  }

  const noteMatch = notesPattern.exec(path);
  if (noteMatch) return { area: 'advising-notes', id: noteMatch[1] ?? null };
  if (path.startsWith(`${notesBase}/`)) return { area: 'advising-notes', id: null };

  const gradeMatch = gradesPattern.exec(path);
  if (gradeMatch) {
    const courseId = gradeMatch[1] ?? null;
    if (courseId === null) return { area: 'grades', courseId: null, semesterId: null };
    const rawSemester = new URLSearchParams(search).get('semesterId') ?? '';
    const semesterId = uuidPattern.test(rawSemester) ? rawSemester : null;
    return { area: 'grades', courseId, semesterId };
  }
  return path.startsWith(`${gradesBase}/`) ? { area: 'grades', courseId: null, semesterId: null } : null;
}
