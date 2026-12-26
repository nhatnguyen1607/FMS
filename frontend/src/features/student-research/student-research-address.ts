const projectsBase = '/student-projects';
const conferencesBase = '/conferences';

export type StudentResearchView =
  | { area: 'student-projects'; id: string | null }
  | { area: 'conferences'; id: string | null };

const projectPattern = /^\/student-projects(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;
const conferencePattern = /^\/conferences(?:\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})?)?\/?$/i;

export function studentResearchAddress(view: StudentResearchView): string {
  const base = view.area === 'student-projects' ? projectsBase : conferencesBase;
  return view.id === null ? base : `${base}/${view.id}`;
}

export function readStudentResearchAddress(pathname: string): StudentResearchView | null {
  const projectMatch = projectPattern.exec(pathname);
  if (projectMatch) return { area: 'student-projects', id: projectMatch[1] ?? null };
  if (pathname.startsWith(`${projectsBase}/`)) return { area: 'student-projects', id: null };
  const conferenceMatch = conferencePattern.exec(pathname);
  if (conferenceMatch) return { area: 'conferences', id: conferenceMatch[1] ?? null };
  return pathname.startsWith(`${conferencesBase}/`) ? { area: 'conferences', id: null } : null;
}
